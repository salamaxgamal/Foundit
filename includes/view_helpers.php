<?php
declare(strict_types=1);

function render_nav(string $active = ''): void
{
    $links = [
        'home' => ['index.php', 'Home'],
        'browse' => ['browse-items.php', 'Browse'],
        'matches' => ['matches.php', 'AI Matches'],
        'lost' => ['report-lost.php', 'Report Lost'],
        'found' => ['report-found.php', 'Report Found'],
    ];
    ?>
    <nav class="navbar">
        <a href="index.php" class="logo" aria-label="FindIt home"><span class="logo-icon" aria-hidden="true"><svg viewBox="0 0 24 24" fill="none"><path d="M12 21s7-5.4 7-12a7 7 0 1 0-14 0c0 6.6 7 12 7 12Z" stroke="currentColor" stroke-width="1.8"/><circle cx="12" cy="9" r="2.2" stroke="currentColor" stroke-width="1.8"/></svg></span><h2>FindIt</h2></a>
        <ul class="nav-links">
            <?php foreach ($links as $key => [$url, $label]): ?>
                <li><a href="<?= e($url) ?>"<?= $active === $key ? ' class="active"' : '' ?>><?= e($label) ?></a></li>
            <?php endforeach; ?>
        </ul>
        <div class="nav-right">
            <?php if (!empty($_SESSION['user_id'])): ?>
                <span class="nav-user"><svg viewBox="0 0 24 24" fill="none" aria-hidden="true"><circle cx="12" cy="8" r="3.3" stroke="currentColor" stroke-width="1.7"/><path d="M5.5 20a6.5 6.5 0 0 1 13 0" stroke="currentColor" stroke-width="1.7" stroke-linecap="round"/></svg><?= e($_SESSION['user_name'] ?? 'Member') ?></span>
                <a href="logout.php">Log out</a>
            <?php else: ?>
                <a href="login.php">Log in</a>
                <a href="register.php">Create account</a>
            <?php endif; ?>
        </div>
    </nav>
    <?php
}

function ensure_default_categories(PDO $pdo): array
{
    $names = ['Electronics', 'Wallet', 'Clothing', 'Books', 'Keys', 'Bags', 'Accessories', 'Other'];
    $insert = $pdo->prepare('INSERT IGNORE INTO categories (name) VALUES (?)');
    foreach ($names as $name) {
        $insert->execute([$name]);
    }
    return $pdo->query('SELECT id, name FROM categories ORDER BY name')->fetchAll();
}

function category_slug(string $name): string
{
    $slug = strtolower(trim((string)preg_replace('/[^a-zA-Z0-9]+/', '-', $name), '-'));
    return $slug !== '' ? $slug : 'other';
}

