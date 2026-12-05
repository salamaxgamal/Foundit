<?php
require __DIR__ . '/includes/bootstrap.php';
require __DIR__ . '/config/database.php';
require __DIR__ . '/includes/view_helpers.php';
$reportId = filter_input(INPUT_GET, 'id', FILTER_VALIDATE_INT);
$statement = $pdo->prepare(
    "SELECT r.*, c.name AS category_name
     FROM reports r LEFT JOIN categories c ON c.id = r.category_id
     WHERE r.id = ? AND r.status IN ('active', 'matched') LIMIT 1"
);
$statement->execute([$reportId ?: 0]);
$report = $statement->fetch();
if (!$report) {
    http_response_code(404);
    $pageTitle = 'Report not found';
} else {
    $pageTitle = $report['item_name'];
    $imagesQuery = $pdo->prepare('SELECT id FROM report_images WHERE report_id = ? ORDER BY is_primary DESC, id ASC');
    $imagesQuery->execute([(int)$report['id']]);
    $images = $imagesQuery->fetchAll();
}
?>
<!DOCTYPE html>
<html lang="en">
<head><meta charset="UTF-8"><meta name="viewport" content="width=device-width, initial-scale=1.0"><title><?= e($pageTitle) ?> - FindIt</title><link rel="stylesheet" href="style.css"></head>
<body>
    <?php render_nav('browse'); ?>
    <main class="browse-page detail-page">
        <?php if (!$report): ?>
            <h1>Report not found</h1><p>This report may have been closed or removed.</p>
        <?php else: ?>
            <a href="browse-items.php">← Back to reports</a>
            <div class="detail-card">
                <?php if ($images): ?><div class="detail-images"><?php foreach ($images as $image): ?><img src="item-image.php?id=<?= (int)$image['id'] ?>" alt="<?= e($report['item_name']) ?>"><?php endforeach; ?></div><?php endif; ?>
                <span class="item-category"><?= e($report['category_name'] ?? 'Other') ?></span>
                <span class="item-status <?= $report['report_type'] === 'lost' ? 'lost-status' : 'found-status' ?>"><?= strtoupper(e($report['report_type'])) ?></span>
                <h1><?= e($report['item_name']) ?></h1>
                <p><?= nl2br(e($report['description'] ?? 'No description provided.')) ?></p>
                <p><strong>Location:</strong> <?= e($report['location_text']) ?></p>
                <p><strong>Date:</strong> <?= e($report['event_date']) ?></p>
            </div>
        <?php endif; ?>
    </main>
</body>
</html>
