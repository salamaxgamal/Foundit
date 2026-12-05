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

function run_ai_matching(PDO $pdo, int $reportId, string $reportType): array
{
    if (!extension_loaded('curl')) {
        return ['available' => false, 'saved' => 0];
    }

    $queryStatement = $pdo->prepare(
        'SELECT storage_path, mime_type FROM report_images WHERE report_id = ? ORDER BY is_primary DESC, id ASC LIMIT 3'
    );
    $queryStatement->execute([$reportId]);
    $queryImages = $queryStatement->fetchAll();

    $oppositeType = $reportType === 'lost' ? 'found' : 'lost';
    $candidateStatement = $pdo->prepare(
        "SELECT r.id AS report_id, ri.storage_path, ri.mime_type
         FROM reports r
         INNER JOIN report_images ri ON ri.report_id = r.id AND ri.is_primary = 1
         WHERE r.report_type = ? AND r.status IN ('active', 'matched') AND r.id <> ?
         ORDER BY r.created_at DESC
         LIMIT 25"
    );
    $candidateStatement->execute([$oppositeType, $reportId]);
    $candidates = $candidateStatement->fetchAll();

    if (!$queryImages || !$candidates) {
        return ['available' => true, 'saved' => 0];
    }

    $postFields = ['candidate_report_ids' => json_encode(array_map(static fn($row) => (int)$row['report_id'], $candidates))];
    foreach ($queryImages as $index => $image) {
        $path = ai_local_image_path((string)$image['storage_path']);
        if (!$path) {
            return ['available' => false, 'saved' => 0];
        }
        $postFields['query_' . $index] = new CURLFile($path, (string)$image['mime_type'], basename($path));
    }
    foreach ($candidates as $index => $image) {
        $path = ai_local_image_path((string)$image['storage_path']);
        if (!$path) {
            return ['available' => false, 'saved' => 0];
        }
        $postFields['candidate_' . $index] = new CURLFile($path, (string)$image['mime_type'], basename($path));
    }

    $serviceUrl = getenv('FINDIT_AI_URL') ?: 'http://127.0.0.1:8000/match';
    $curl = curl_init($serviceUrl);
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
        }
        return ['available' => false, 'saved' => 0];
    }

    $payload = json_decode($response, true);
    if (!is_array($payload) || !isset($payload['matches']) || !is_array($payload['matches'])) {
        return ['available' => false, 'saved' => 0];
    }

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
            $candidateId = (int)($match['report_id'] ?? 0);
            $score = (float)($match['similarity_score'] ?? 0);
            if ($candidateId < 1 || $score < $threshold || $score > 100) {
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

            $message = sprintf('Possible match: "%s" and "%s" have %.2f%% visual similarity.', $lostReport['item_name'], $foundReport['item_name'], $score);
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
