<?php
require __DIR__ . '/bootstrap.php';
require_login();
require __DIR__ . '/../config/database.php';

if (!isset($reportType) || !in_array($reportType, ['lost', 'found'], true)) {
    http_response_code(403);
    exit('Invalid report type.');
}

function return_with_error(string $message, string $reportType): void
{
    $_SESSION['report_error'] = $message;
    header('Location: report-' . ($reportType === 'lost' ? 'lost' : 'found') . '.php');
    exit;
}

if ($_SERVER['REQUEST_METHOD'] !== 'POST') {
    http_response_code(405);
    exit('Method not allowed.');
}
verify_csrf_token();

$itemName = trim((string)($_POST['item_name'] ?? ''));
$description = trim((string)($_POST['description'] ?? ''));
$location = trim((string)($_POST['location_text'] ?? ''));
$eventDate = (string)($_POST['event_date'] ?? '');
$categoryName = trim((string)($_POST['category_name'] ?? ''));
$files = $_FILES['photos'] ?? null;

$date = DateTimeImmutable::createFromFormat('!Y-m-d', $eventDate);
$dateErrors = DateTimeImmutable::getLastErrors();
$validDate = $date && ($dateErrors === false || ($dateErrors['warning_count'] === 0 && $dateErrors['error_count'] === 0)) && $date->format('Y-m-d') === $eventDate;

if ($itemName === '' || mb_strlen($itemName) > 150 || $location === '' || mb_strlen($location) > 255 || !$validDate || $categoryName === '' || mb_strlen($categoryName) > 100) {
    return_with_error('راجع اسم الشيء والتصنيف والمكان والتاريخ.', $reportType);
}
if (mb_strlen($description) > 5000) {
    return_with_error('الوصف أطول من المسموح.', $reportType);
}

if (!$files || !isset($files['name']) || !is_array($files['name'])) {
    return_with_error('اختر صورة واحدة على الأقل.', $reportType);
}
$fileCount = count(array_filter($files['name'], static fn($name) => (string)$name !== ''));
if ($fileCount < 1 || $fileCount > 3) {
    return_with_error('اختر من صورة إلى 3 صور فقط.', $reportType);
}

$allowedTypes = ['image/jpeg' => 'jpg', 'image/png' => 'png', 'image/webp' => 'webp'];
$finfo = new finfo(FILEINFO_MIME_TYPE);
$preparedFiles = [];
foreach ($files['name'] as $index => $originalName) {
    if ((string)$originalName === '') {
        continue;
    }
    $uploadError = $files['error'][$index] ?? UPLOAD_ERR_NO_FILE;
    $temporaryPath = $files['tmp_name'][$index] ?? '';
    $size = (int)($files['size'][$index] ?? 0);
    if ($uploadError !== UPLOAD_ERR_OK || $size < 1 || $size > 5 * 1024 * 1024 || !is_uploaded_file($temporaryPath)) {
        return_with_error('كل صورة يجب أن تكون صالحة وألا يتجاوز حجمها 5 ميجابايت.', $reportType);
    }
    $mimeType = $finfo->file($temporaryPath);
    if (!isset($allowedTypes[$mimeType])) {
        return_with_error('نوع صورة غير مدعوم. استخدم JPG أو PNG أو WEBP.', $reportType);
    }
    $preparedFiles[] = [
        'tmp_name' => $temporaryPath,
        'original_name' => basename((string)$originalName),
        'size' => $size,
        'mime_type' => $mimeType,
        'extension' => $allowedTypes[$mimeType],
    ];
}

$uploadDirectory = __DIR__ . '/../storage/uploads';
if (!is_dir($uploadDirectory) && !mkdir($uploadDirectory, 0750, true) && !is_dir($uploadDirectory)) {
    return_with_error('تعذر تجهيز مجلد حفظ الصور.', $reportType);
}

$movedFiles = [];
foreach ($preparedFiles as $index => &$file) {
    $fileName = bin2hex(random_bytes(16)) . '.' . $file['extension'];
    $absolutePath = $uploadDirectory . DIRECTORY_SEPARATOR . $fileName;
    if (!move_uploaded_file($file['tmp_name'], $absolutePath)) {
        foreach ($movedFiles as $movedPath) {
            if (is_file($movedPath)) {
                unlink($movedPath);
            }
        }
        return_with_error('تعذر حفظ إحدى الصور. حاول مرة أخرى.', $reportType);
    }
    $file['storage_path'] = 'storage/uploads/' . $fileName;
    $movedFiles[] = $absolutePath;
}
unset($file);

try {
    $pdo->beginTransaction();
    $categoryInsert = $pdo->prepare('INSERT IGNORE INTO categories (name) VALUES (?)');
    $categoryInsert->execute([$categoryName]);
    $categoryQuery = $pdo->prepare('SELECT id FROM categories WHERE name = ? LIMIT 1');
    $categoryQuery->execute([$categoryName]);
    $categoryId = (int)$categoryQuery->fetchColumn();
    if ($categoryId < 1) {
        throw new RuntimeException('Category could not be resolved.');
    }

    $insertReport = $pdo->prepare(
        'INSERT INTO reports (user_id, category_id, report_type, item_name, description, location_text, event_date) VALUES (?, ?, ?, ?, ?, ?, ?)'
    );
    $insertReport->execute([
        (int)$_SESSION['user_id'],
        $categoryId,
        $reportType,
        $itemName,
        $description !== '' ? $description : null,
        $location,
        $eventDate,
    ]);
    $reportId = (int)$pdo->lastInsertId();

    $insertImage = $pdo->prepare(
        'INSERT INTO report_images (report_id, storage_path, original_file_name, mime_type, file_size_bytes, is_primary) VALUES (?, ?, ?, ?, ?, ?)'
    );
    foreach ($preparedFiles as $index => $file) {
        $insertImage->execute([
            $reportId,
            $file['storage_path'],
            $file['original_name'],
            $file['mime_type'],
            $file['size'],
            $index === 0 ? 1 : 0,
        ]);
    }
    $pdo->commit();
} catch (Throwable $exception) {
    if ($pdo->inTransaction()) {
        $pdo->rollBack();
    }
    foreach ($movedFiles as $movedPath) {
        if (is_file($movedPath)) {
            unlink($movedPath);
        }
    }
    error_log($exception->getMessage());
    return_with_error('تعذر حفظ البلاغ. راجع اتصال قاعدة البيانات والجداول.', $reportType);
}

require __DIR__ . '/ai_matcher.php';
$aiResult = run_ai_matching($pdo, $reportId, $reportType);
if (!$aiResult['available']) {
    $_SESSION['report_success'] = 'Report saved. Start the FindIt AI service to check for visual matches.';
} elseif ($aiResult['saved'] > 0) {
    $_SESSION['report_success'] = 'Report saved. ' . (int)$aiResult['saved'] . ' potential AI match(es) found. Open AI Matches to review them.';
} else {
    $_SESSION['report_success'] = 'Report saved. No potential match above the current similarity threshold was found.';
}
header('Location: browse-items.php');
exit;
