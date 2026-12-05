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
        <div class="badge">🧠 AI-Powered Lost &amp; Found Platform</div>
        <h1>Lost something?<br><span>We'll find it.</span></h1>
        <p class="description">Report lost or found items. FindIt keeps reports together so they can be reviewed and matched.</p>
        <div class="buttons">
            <a href="report-lost.php" class="btn lost">📋 Report Lost Item</a>
            <a href="report-found.php" class="btn found">🔍 Report Found Item</a>
            <a href="browse-items.php" class="btn browse">📁 Browse All Items</a>
        </div>
        <div class="stats">
            <div class="stat"><h2><?= $totals['lost'] ?></h2><p>Items Lost</p></div>
            <div class="stat"><h2><?= $totals['found'] ?></h2><p>Items Found</p></div>
            <div class="stat"><h2><?= $totals['returned'] ?></h2><p>Reunited 🎉</p></div>
        </div>
    </main>
</body>
</html>
