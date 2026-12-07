<?php
declare(strict_types=1);

function ai_local_image_path(string $relativePath): ?string
{
    if (!str_starts_with($relativePath, 'storage/uploads/')) {
        return null;
    }

    $uploadRoot = realpath(__DIR__ . '/../storage/uploads');
    $path = realpath(__DIR__ . '/../' . $relativePath);
    if (!$uploadRoot || !$path || strpos($path, $uploadRoot . DIRECTORY_SEPARATOR) !== 0 || !is_file($path)) {
        return null;
    }
    return $path;
}

function ai_service_endpoint(string $endpoint): string
{
    $configuredUrl = getenv('FINDIT_AI_URL') ?: 'http://127.0.0.1:8000/match';
    $baseUrl = preg_replace('~/(match|index)/?$~i', '', $configuredUrl);
    return rtrim($baseUrl ?: $configuredUrl, '/') . '/' . $endpoint;
}

function ai_post_request(string $endpoint, array $postFields): ?array
{
    if (!extension_loaded('curl')) {
        return null;
    }

    $curl = curl_init(ai_service_endpoint($endpoint));
    curl_setopt_array($curl, [
        CURLOPT_POST => true,
        CURLOPT_POSTFIELDS => $postFields,
        CURLOPT_RETURNTRANSFER => true,
        CURLOPT_CONNECTTIMEOUT => 5,
        CURLOPT_TIMEOUT => 240,
        CURLOPT_HTTPHEADER => ['Accept: application/json'],
    ]);
    $response = curl_exec($curl);
    $httpStatus = (int)curl_getinfo($curl, CURLINFO_HTTP_CODE);
    $curlError = curl_error($curl);
    curl_close($curl);

    if ($response === false || $httpStatus < 200 || $httpStatus >= 300) {
        if ($curlError !== '') {
            error_log('FindIt AI service: ' . $curlError);
        } elseif ($response !== false) {
            error_log('FindIt AI service returned HTTP ' . $httpStatus . ': ' . substr((string)$response, 0, 500));
        }
        return null;
    }

    $payload = json_decode((string)$response, true);
    return is_array($payload) ? $payload : null;
}

function ai_index_image_rows(array $rows): bool
{
    if (!$rows) {
        return true;
    }
    if (count($rows) > 8) {
        return false;
    }

    $metadata = [];
    $postFields = [];
    foreach (array_values($rows) as $index => $row) {
        $path = ai_local_image_path((string)($row['storage_path'] ?? ''));
        $imageId = (int)($row['image_id'] ?? 0);
        $reportId = (int)($row['report_id'] ?? 0);
        $reportType = (string)($row['report_type'] ?? '');
        $reportStatus = (string)($row['report_status'] ?? 'active');
        if (!$path || $imageId < 1 || $reportId < 1 || !in_array($reportType, ['lost', 'found'], true)) {
            return false;
        }
        $metadata[] = [
            'image_id' => $imageId,
            'report_id' => $reportId,
            'report_type' => $reportType,
            'report_status' => $reportStatus,
        ];
        $postFields['image_' . $index] = new CURLFile(
            $path,
            (string)($row['mime_type'] ?? 'application/octet-stream'),
            basename($path)
        );
    }
    $postFields['images'] = json_encode($metadata, JSON_THROW_ON_ERROR);
    $payload = ai_post_request('index', $postFields);
    return $payload !== null && (int)($payload['indexed'] ?? 0) === count($rows);
}

function run_ai_matching(PDO $pdo, int $reportId, string $reportType): array
{
    if (!extension_loaded('curl')) {
        return ['available' => false, 'saved' => 0];
    }

    $queryStatement = $pdo->prepare(
        'SELECT ri.id AS image_id, ri.storage_path, ri.mime_type, r.status AS report_status
         FROM report_images ri
         INNER JOIN reports r ON r.id = ri.report_id
         WHERE ri.report_id = ?
         ORDER BY ri.is_primary DESC, ri.id ASC
         LIMIT 3'
    );
    $queryStatement->execute([$reportId]);
    $queryImages = $queryStatement->fetchAll();
    if (!$queryImages) {
        return ['available' => true, 'saved' => 0];
    }

    $reportStatus = (string)($queryImages[0]['report_status'] ?? 'active');
    $postFields = [
        'report_id' => (string)$reportId,
        'report_type' => $reportType,
        'report_status' => $reportStatus,
        'image_ids' => json_encode(array_map(static fn($row) => (int)$row['image_id'], $queryImages), JSON_THROW_ON_ERROR),
    ];
    foreach ($queryImages as $index => $image) {
        $path = ai_local_image_path((string)$image['storage_path']);
        if (!$path) {
            return ['available' => false, 'saved' => 0];
        }
        $postFields['query_' . $index] = new CURLFile($path, (string)$image['mime_type'], basename($path));
    }

    $payload = ai_post_request('match', $postFields);
    if (!is_array($payload) || !isset($payload['matches']) || !is_array($payload['matches'])) {
        return ['available' => false, 'saved' => 0];
    }

    $oppositeType = $reportType === 'lost' ? 'found' : 'lost';
    $candidateIds = [];
    foreach ($payload['matches'] as $match) {
        if (!is_array($match)) {
            continue;
        }
        $candidateId = (int)($match['report_id'] ?? 0);
        if ($candidateId > 0 && $candidateId !== $reportId) {
            $candidateIds[$candidateId] = $candidateId;
        }
    }
    if (!$candidateIds) {
        return ['available' => true, 'saved' => 0];
    }

    $placeholders = implode(',', array_fill(0, count($candidateIds), '?'));
    $eligibleQuery = $pdo->prepare(
        "SELECT id FROM reports
         WHERE report_type = ? AND status IN ('active', 'matched') AND id IN ($placeholders)"
    );
    $eligibleQuery->execute(array_merge([$oppositeType], array_values($candidateIds)));
    $eligibleIds = array_fill_keys(array_map('intval', $eligibleQuery->fetchAll(PDO::FETCH_COLUMN)), true);

    $threshold = (float)(getenv('FINDIT_AI_THRESHOLD') ?: 68.0);
    $reportOwnerQuery = $pdo->prepare('SELECT id, user_id, item_name FROM reports WHERE id = ?');
    $insertMatch = $pdo->prepare(
        "INSERT IGNORE INTO matches (lost_report_id, found_report_id, similarity_score, match_status, model_name, model_version)
         VALUES (?, ?, ?, 'suggested', ?, ?)"
    );
    $insertNotification = $pdo->prepare(
        "INSERT INTO notifications (user_id, match_id, notification_type, title, body) VALUES (?, ?, 'new_match', ?, ?)"
    );
    $saved = 0;
    $modelId = (string)($payload['model'] ?? 'openai/clip-vit-base-patch32');

    try {
        $pdo->beginTransaction();
        foreach ($payload['matches'] as $match) {
            if (!is_array($match)) {
                continue;
            }
            $candidateId = (int)($match['report_id'] ?? 0);
            $score = (float)($match['similarity_score'] ?? 0);
            if (
                $candidateId < 1
                || !isset($eligibleIds[$candidateId])
                || $score < $threshold
                || $score > 100
            ) {
                continue;
            }

            $lostId = $reportType === 'lost' ? $reportId : $candidateId;
            $foundId = $reportType === 'found' ? $reportId : $candidateId;
            $insertMatch->execute([$lostId, $foundId, number_format($score, 2, '.', ''), $modelId, 'clip-vit-base-patch32']);
            if ($insertMatch->rowCount() < 1) {
                continue;
            }
            $matchId = (int)$pdo->lastInsertId();

            $reportOwnerQuery->execute([$lostId]);
            $lostReport = $reportOwnerQuery->fetch();
            $reportOwnerQuery->execute([$foundId]);
            $foundReport = $reportOwnerQuery->fetch();
            if (!$lostReport || !$foundReport) {
                continue;
            }

            $message = sprintf(
                'Possible match: "%s" and "%s" have %.2f%% visual similarity.',
                $lostReport['item_name'],
                $foundReport['item_name'],
                $score
            );
            foreach (array_unique([(int)$lostReport['user_id'], (int)$foundReport['user_id']]) as $userId) {
                $insertNotification->execute([$userId, $matchId, 'Potential item match', $message]);
            }
            $saved++;
        }
        $pdo->commit();
    } catch (Throwable $exception) {
        if ($pdo->inTransaction()) {
            $pdo->rollBack();
        }
        error_log('FindIt AI match save failed: ' . $exception->getMessage());
        return ['available' => false, 'saved' => 0];
    }

    return ['available' => true, 'saved' => $saved];
}
