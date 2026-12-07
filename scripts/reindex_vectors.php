<?php
declare(strict_types=1);

if (PHP_SAPI !== 'cli') {
    http_response_code(404);
    exit;
}

require __DIR__ . '/../config/database.php';
require __DIR__ . '/../includes/ai_matcher.php';

if (!extension_loaded('curl')) {
    fwrite(STDERR, "PHP cURL is required to index images.\n");
    exit(1);
}

$statement = $pdo->query(
    "SELECT ri.id AS image_id, ri.report_id, ri.storage_path, ri.mime_type,
            r.report_type, r.status AS report_status
     FROM report_images ri
     INNER JOIN reports r ON r.id = ri.report_id
     WHERE r.status IN ('active', 'matched')
     ORDER BY ri.id"
);

$indexed = 0;
$batch = [];
while ($row = $statement->fetch()) {
    $batch[] = $row;
    if (count($batch) < 8) {
        continue;
    }
    if (!ai_index_image_rows($batch)) {
        fwrite(STDERR, "Indexing stopped after $indexed images. Check that the FindIt AI service is running.\n");
        exit(1);
    }
    $indexed += count($batch);
    fwrite(STDOUT, "Indexed $indexed images...\n");
    $batch = [];
}

if ($batch && !ai_index_image_rows($batch)) {
    fwrite(STDERR, "Indexing stopped after $indexed images. Check that the FindIt AI service is running.\n");
    exit(1);
}
$indexed += count($batch);
fwrite(STDOUT, "Finished. Indexed $indexed active or matched images into Qdrant.\n");
