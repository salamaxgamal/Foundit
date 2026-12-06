<?php
require __DIR__ . '/includes/bootstrap.php';
require __DIR__ . '/config/database.php';
require __DIR__ . '/includes/view_helpers.php';

$categories = ensure_default_categories($pdo);
$statement = $pdo->query(
    "SELECT r.id, r.report_type, r.item_name, r.description, r.location_text, r.event_date, r.status,
            c.name AS category_name, ri.id AS image_id
     FROM reports r
     LEFT JOIN categories c ON c.id = r.category_id
     LEFT JOIN report_images ri ON ri.id = (
       SELECT ri2.id FROM report_images ri2
       WHERE ri2.report_id = r.id
       ORDER BY ri2.is_primary DESC, ri2.id ASC LIMIT 1
     )
     WHERE r.status IN ('active', 'matched')
     ORDER BY r.created_at DESC
     LIMIT 100"
);
$reports = $statement->fetchAll();
$successMessage = $_SESSION['report_success'] ?? '';
unset($_SESSION['report_success']);
?>
<!DOCTYPE html>
<html lang="en">
<head>
    <meta charset="UTF-8"><meta name="viewport" content="width=device-width, initial-scale=1.0">
    <title>Browse Items - FindIt</title><link rel="stylesheet" href="style.css">
</head>
<body>
    <?php render_nav('browse'); ?>
    <main class="browse-page">
        <header class="browse-header"><h1>Browse Items</h1><p>Search and explore lost and found items in your community.</p></header>
        <?php if ($successMessage !== ''): ?><div class="success-banner"><?= e($successMessage) ?></div><?php endif; ?>
        <section class="browse-filters">
            <div class="search-box"><svg viewBox="0 0 24 24" fill="none" aria-hidden="true"><circle cx="10.5" cy="10.5" r="6.2" stroke="currentColor" stroke-width="1.7"/><path d="m15 15 4.5 4.5" stroke="currentColor" stroke-width="1.7" stroke-linecap="round"/></svg><input type="text" id="searchInput" placeholder="Search by item name or description..." aria-label="Search reports"></div>
            <div class="filter-row">
                <select id="typeFilter"><option value="all">All Items</option><option value="lost">Lost Items</option><option value="found">Found Items</option></select>
                <select id="categoryFilter"><option value="all">All Categories</option><?php foreach ($categories as $category): ?><option value="<?= e(category_slug($category['name'])) ?>"><?= e($category['name']) ?></option><?php endforeach; ?></select>
            </div>
        </section>
        <div class="results-header"><h2>Recent Reports</h2><p id="resultsCount"><?= count($reports) ?> items found</p></div>
        <section class="items-grid" id="itemsGrid">
            <?php foreach ($reports as $report): ?>
                <?php $categoryName = (string)($report['category_name'] ?? 'Other'); ?>
                <article class="item-card" data-type="<?= e($report['report_type']) ?>" data-category="<?= e(category_slug($categoryName)) ?>">
                    <a class="item-image <?= $report['image_id'] ? 'has-photo' : '' ?>" href="view-item.php?id=<?= (int)$report['id'] ?>">
                        <?php if ($report['image_id']): ?><img src="item-image.php?id=<?= (int)$report['image_id'] ?>" alt="<?= e($report['item_name']) ?>">
                        <?php else: ?><span class="item-placeholder" aria-hidden="true"><svg viewBox="0 0 64 64" fill="none"><path d="m12 21 20-10 20 10v22L32 54 12 43V21Z" stroke="currentColor" stroke-width="2.2" stroke-linejoin="round"/><path d="m13 21 19 10 19-10M32 31v22M22 16l20 11" stroke="currentColor" stroke-width="2.2" stroke-linejoin="round"/></svg></span><?php endif; ?>
                        <span class="item-status <?= $report['report_type'] === 'lost' ? 'lost-status' : 'found-status' ?>"><?= strtoupper(e($report['report_type'])) ?></span>
                    </a>
                    <div class="item-info">
                        <span class="item-category"><?= e($categoryName) ?></span>
                        <h3><?= e($report['item_name']) ?></h3>
                        <p><?= e(mb_strimwidth((string)($report['description'] ?? ''), 0, 130, '…', 'UTF-8')) ?></p>
                        <div class="item-meta"><span class="item-meta-detail"><svg viewBox="0 0 24 24" fill="none" aria-hidden="true"><path d="M19 10c0 5-7 11-7 11S5 15 5 10a7 7 0 1 1 14 0Z" stroke="currentColor" stroke-width="1.6"/><circle cx="12" cy="10" r="2.2" stroke="currentColor" stroke-width="1.6"/></svg><?= e($report['location_text']) ?></span><span class="item-meta-detail"><svg viewBox="0 0 24 24" fill="none" aria-hidden="true"><rect x="4" y="6" width="16" height="14" rx="2" stroke="currentColor" stroke-width="1.6"/><path d="M8 4v4m8-4v4M4 10h16" stroke="currentColor" stroke-width="1.6" stroke-linecap="round"/></svg><?= e($report['event_date']) ?></span></div>
                        <a href="view-item.php?id=<?= (int)$report['id'] ?>" class="view-item-btn">View Details</a>
                    </div>
                </article>
            <?php endforeach; ?>
        </section>
        <div class="no-results" id="noResults"<?= count($reports) === 0 ? ' style="display:block"' : '' ?>><svg viewBox="0 0 24 24" fill="none" aria-hidden="true"><circle cx="10.5" cy="10.5" r="6.2" stroke="currentColor" stroke-width="1.6"/><path d="m15 15 4.5 4.5" stroke="currentColor" stroke-width="1.6" stroke-linecap="round"/></svg><h3>No Items Found</h3><p>Try changing your search or filters.</p></div>
        <section class="browse-cta"><h2>Can't find your item?</h2><p>Submit a report and let our community help you.</p><div><a href="report-lost.php" class="cta-lost">Report Lost Item</a><a href="report-found.php" class="cta-found">Report Found Item</a></div></section>
    </main>
    <script>
        const searchInput = document.getElementById('searchInput');
        const typeFilter = document.getElementById('typeFilter');
        const categoryFilter = document.getElementById('categoryFilter');
        const itemCards = document.querySelectorAll('.item-card');
        const resultsCount = document.getElementById('resultsCount');
        const noResults = document.getElementById('noResults');
        function filterItems() {
            const query = searchInput.value.toLowerCase().trim();
            let visible = 0;
            itemCards.forEach(card => {
                const show = card.textContent.toLowerCase().includes(query)
                    && (typeFilter.value === 'all' || card.dataset.type === typeFilter.value)
                    && (categoryFilter.value === 'all' || card.dataset.category === categoryFilter.value);
                card.style.display = show ? '' : 'none';
                if (show) visible++;
            });
            resultsCount.textContent = visible + ' items found';
            noResults.style.display = visible === 0 ? 'block' : 'none';
        }
        searchInput.addEventListener('input', filterItems);
        typeFilter.addEventListener('change', filterItems);
        categoryFilter.addEventListener('change', filterItems);
    </script>
</body>
</html>
