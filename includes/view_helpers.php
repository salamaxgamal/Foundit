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
        <a href="index.php" class="logo"><span class="logo-icon">●</span><h2>FindIt</h2></a>
        <ul class="nav-links">
            <?php foreach ($links as $key => [$url, $label]): ?>
                <li><a href="<?= e($url) ?>"<?= $active === $key ? ' class="active"' : '' ?>><?= e($label) ?></a></li>
            <?php endforeach; ?>
        </ul>
        <div class="nav-right">
            <?php if (!empty($_SESSION['user_id'])): ?>
                <span>👤 <?= e($_SESSION['user_name'] ?? 'Member') ?></span>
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
