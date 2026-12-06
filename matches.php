<?php
require __DIR__ . '/includes/bootstrap.php';
require_login();
require __DIR__ . '/config/database.php';
require __DIR__ . '/includes/view_helpers.php';

$userId = (int)$_SESSION['user_id'];
$statement = $pdo->prepare(
    "SELECT m.id, m.similarity_score, m.match_status, m.created_at,
            CASE WHEN l.user_id = ? THEN f.id ELSE l.id END AS candidate_id,
            CASE WHEN l.user_id = ? THEN f.report_type ELSE l.report_type END AS candidate_type,
            CASE WHEN l.user_id = ? THEN f.item_name ELSE l.item_name END AS candidate_name,
            CASE WHEN l.user_id = ? THEN f.location_text ELSE l.location_text END AS candidate_location
     FROM matches m
     INNER JOIN reports l ON l.id = m.lost_report_id
     INNER JOIN reports f ON f.id = m.found_report_id
     WHERE (l.user_id = ? OR f.user_id = ?)
       AND m.match_status <> 'rejected'
       AND l.status <> 'closed' AND f.status <> 'closed'
     ORDER BY m.similarity_score DESC, m.created_at DESC"
);
$statement->execute([$userId, $userId, $userId, $userId, $userId, $userId]);
$matches = $statement->fetchAll();
?>
<!DOCTYPE html>
<html lang="en">
<head><meta charset="UTF-8"><meta name="viewport" content="width=device-width, initial-scale=1.0"><title>AI Matches - FindIt</title><link rel="stylesheet" href="style.css"></head>
<body>
    <?php render_nav('matches'); ?>
    <main class="browse-page">
        <header class="browse-header"><h1>AI Matches</h1><p>Possible matching reports ranked by visual similarity.</p></header>
        <?php if ($matches): ?>
            <section class="match-list">
                <?php foreach ($matches as $match): ?>
                    <article class="match-card">
                        <div class="match-score"><strong><?= number_format((float)$match['similarity_score'], 1) ?>%</strong><span>visual similarity</span></div>
                        <div class="match-details"><span class="item-category"><?= e(strtoupper($match['candidate_type'])) ?> REPORT</span><h2><?= e($match['candidate_name']) ?></h2><p class="match-location"><svg viewBox="0 0 24 24" fill="none" aria-hidden="true"><path d="M19 10c0 5-7 11-7 11S5 15 5 10a7 7 0 1 1 14 0Z" stroke="currentColor" stroke-width="1.6"/><circle cx="12" cy="10" r="2.2" stroke="currentColor" stroke-width="1.6"/></svg><?= e($match['candidate_location']) ?></p><p>Status: <?= e(ucfirst($match['match_status'])) ?></p></div>
                        <a class="view-item-btn" href="view-item.php?id=<?= (int)$match['candidate_id'] ?>">View Report</a>
                    </article>
                <?php endforeach; ?>
            </section>
        <?php else: ?>
            <div class="empty-matches"><h2>No AI matches yet</h2><p>When a similar report is found, it will appear here.</p><a class="btn browse" href="browse-items.php">Browse Reports</a></div>
        <?php endif; ?>
    </main>
</body>
</html>
