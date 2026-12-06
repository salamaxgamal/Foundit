<?php
require __DIR__ . '/includes/bootstrap.php';
require __DIR__ . '/config/database.php';
require __DIR__ . '/includes/view_helpers.php';

$totals = ['lost' => 0, 'found' => 0, 'returned' => 0];
$statement = $pdo->query("SELECT report_type, COUNT(*) AS total FROM reports WHERE status <> 'closed' GROUP BY report_type");
foreach ($statement->fetchAll() as $row) {
    $totals[$row['report_type']] = (int)$row['total'];
}
$totals['returned'] = (int)$pdo->query("SELECT COUNT(*) FROM reports WHERE status = 'returned'")->fetchColumn();
?>
<!DOCTYPE html>
<html lang="en">
<head>
    <meta charset="UTF-8">
    <meta name="viewport" content="width=device-width, initial-scale=1.0">
    <title>FindIt - Lost &amp; Found</title>
    <link rel="stylesheet" href="style.css">
</head>
<body>
    <?php render_nav('home'); ?>
    <main class="hero">
        <div class="badge">AI-Powered Lost &amp; Found Platform</div>
        <h1>Lost something?<br><span>We'll find it.</span></h1>
        <p class="description">Report lost or found items. FindIt keeps reports together so they can be reviewed and matched.</p>
        <div class="buttons">
            <a href="report-lost.php" class="btn lost"><svg viewBox="0 0 24 24" fill="none" aria-hidden="true"><path d="M8 4.5h-2A1.5 1.5 0 0 0 4.5 6v13A1.5 1.5 0 0 0 6 20.5h12a1.5 1.5 0 0 0 1.5-1.5V6A1.5 1.5 0 0 0 18 4.5h-2" stroke="currentColor" stroke-width="1.7" stroke-linejoin="round"/><rect x="8" y="3" width="8" height="4" rx="1.5" stroke="currentColor" stroke-width="1.7"/><path d="M8 12h8m-8 4h5" stroke="currentColor" stroke-width="1.7" stroke-linecap="round"/></svg>Report Lost Item</a>
            <a href="report-found.php" class="btn found"><svg viewBox="0 0 24 24" fill="none" aria-hidden="true"><path d="m3.5 7.5 8.5-4 8.5 4v9l-8.5 4-8.5-4v-9Z" stroke="currentColor" stroke-width="1.7" stroke-linejoin="round"/><path d="m3.8 7.7 8.2 4 8.2-4M12 12v8.2" stroke="currentColor" stroke-width="1.7" stroke-linejoin="round"/></svg>Report Found Item</a>
            <a href="browse-items.php" class="btn browse"><svg viewBox="0 0 24 24" fill="none" aria-hidden="true"><rect x="4" y="4" width="6" height="6" rx="1" stroke="currentColor" stroke-width="1.7"/><rect x="14" y="4" width="6" height="6" rx="1" stroke="currentColor" stroke-width="1.7"/><rect x="4" y="14" width="6" height="6" rx="1" stroke="currentColor" stroke-width="1.7"/><rect x="14" y="14" width="6" height="6" rx="1" stroke="currentColor" stroke-width="1.7"/></svg>Browse All Items</a>
        </div>
        <div class="stats">
            <div class="stat"><h2><?= $totals['lost'] ?></h2><p>Items Lost</p></div>
            <div class="stat"><h2><?= $totals['found'] ?></h2><p>Items Found</p></div>
            <div class="stat"><h2><?= $totals['returned'] ?></h2><p>Reunited</p></div>
        </div>
    </main>
</body>
</html>
