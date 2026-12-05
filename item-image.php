<?php
require __DIR__ . '/config/database.php';

$imageId = filter_input(INPUT_GET, 'id', FILTER_VALIDATE_INT);
if (!$imageId || $imageId < 1) {
    http_response_code(404);
    exit;
}

$statement = $pdo->prepare(
    "SELECT ri.storage_path, ri.mime_type
     FROM report_images ri
     INNER JOIN reports r ON r.id = ri.report_id
     WHERE ri.id = ? AND r.status IN ('active', 'matched')
     LIMIT 1"
);
$statement->execute([$imageId]);
$image = $statement->fetch();
$allowedMimes = ['image/jpeg', 'image/png', 'image/webp'];
if (!$image || !in_array($image['mime_type'], $allowedMimes, true) || !str_starts_with($image['storage_path'], 'storage/uploads/')) {
    http_response_code(404);
    exit;
}

$uploadRoot = realpath(__DIR__ . '/storage/uploads');
$filePath = $uploadRoot ? realpath(__DIR__ . '/' . $image['storage_path']) : false;
if (!$uploadRoot || !$filePath || strpos($filePath, $uploadRoot . DIRECTORY_SEPARATOR) !== 0 || !is_file($filePath)) {
    http_response_code(404);
    exit;
}

header('Content-Type: ' . $image['mime_type']);
header('Content-Length: ' . (string)filesize($filePath));
header('X-Content-Type-Options: nosniff');
header('Cache-Control: private, max-age=300');
readfile($filePath);
