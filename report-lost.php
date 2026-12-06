<?php
require __DIR__ . '/includes/bootstrap.php';
require_login();
require __DIR__ . '/config/database.php';
require __DIR__ . '/includes/view_helpers.php';
$categories = ensure_default_categories($pdo);
$errorMessage = $_SESSION['report_error'] ?? '';
unset($_SESSION['report_error']);
?>
<!DOCTYPE html>
<html lang="en">
<head>
    <meta charset="UTF-8"><meta name="viewport" content="width=device-width, initial-scale=1.0">
    <title>Report Lost Item - FindIt</title><link rel="stylesheet" href="style.css">
</head>
<body>
    <?php render_nav('lost'); ?>
    <main class="report-section">
        <div class="report-heading"><h1>Report a Lost Item</h1><p>The more details you provide, the easier it is to identify your item.</p></div>
        <?php if ($errorMessage !== ''): ?><div class="error-banner"><?= e($errorMessage) ?></div><?php endif; ?>
        <div class="report-tabs">
            <a href="report-lost.php" class="tab active-tab"><svg viewBox="0 0 24 24" fill="none" aria-hidden="true"><circle cx="10.5" cy="10.5" r="6.2" stroke="currentColor" stroke-width="1.7"/><path d="m15 15 4.5 4.5" stroke="currentColor" stroke-width="1.7" stroke-linecap="round"/></svg>I Lost Something</a>
            <a href="report-found.php" class="tab"><svg viewBox="0 0 24 24" fill="none" aria-hidden="true"><path d="m3.5 7.5 8.5-4 8.5 4v9l-8.5 4-8.5-4v-9Z" stroke="currentColor" stroke-width="1.7" stroke-linejoin="round"/><path d="m3.8 7.7 8.2 4 8.2-4M12 12v8.2" stroke="currentColor" stroke-width="1.7" stroke-linejoin="round"/></svg>I Found Something</a>
        </div>
        <form class="report-form" action="submit-lost.php" method="post" enctype="multipart/form-data">
            <input type="hidden" name="csrf_token" value="<?= e(csrf_token()) ?>">
            <div class="form-row">
                <div class="form-group"><label>Item Name <span>*</span></label><input type="text" name="item_name" maxlength="150" placeholder="e.g. Black Leather Wallet" required></div>
                <div class="form-group"><label>Category <span>*</span></label><select name="category_name" required><option value="">Select a category</option><?php foreach ($categories as $category): ?><option value="<?= e($category['name']) ?>"><?= e($category['name']) ?></option><?php endforeach; ?></select></div>
            </div>
            <div class="form-group"><label>Description <span>*</span></label><textarea name="description" rows="5" maxlength="5000" placeholder="Describe the item: color, brand, size and distinguishing marks..." required></textarea><small>Detailed descriptions can help identify your item.</small></div>
            <div class="form-row">
                <div class="form-group"><label>Last Seen Location <span>*</span></label><input type="text" name="location_text" maxlength="255" placeholder="e.g. University Library" required></div>
                <div class="form-group"><label>Date Lost <span>*</span></label><input type="date" name="event_date" required></div>
            </div>
            <div class="form-group"><label>Upload Photo(s) <span>*</span></label><input type="file" name="photos[]" accept="image/jpeg,image/png,image/webp" multiple required><small>Choose up to 3 JPG, PNG, or WEBP images, maximum 5 MB each.</small></div>
            <p class="form-note">This report will be saved to your account: <?= e($_SESSION['user_name'] ?? '') ?></p>
            <div class="form-buttons"><button type="submit" class="submit-btn"><svg viewBox="0 0 24 24" fill="none" aria-hidden="true"><path d="M8 4.5h-2A1.5 1.5 0 0 0 4.5 6v13A1.5 1.5 0 0 0 6 20.5h12a1.5 1.5 0 0 0 1.5-1.5V6A1.5 1.5 0 0 0 18 4.5h-2" stroke="currentColor" stroke-width="1.7" stroke-linejoin="round"/><rect x="8" y="3" width="8" height="4" rx="1.5" stroke="currentColor" stroke-width="1.7"/><path d="M8 12h8m-8 4h5" stroke="currentColor" stroke-width="1.7" stroke-linecap="round"/></svg>Submit Lost Report</button><a href="index.php" class="cancel-btn">Cancel</a></div>
        </form>
    </main>
</body>
</html>
