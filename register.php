<?php
require __DIR__ . '/includes/bootstrap.php';
require __DIR__ . '/config/database.php';
require __DIR__ . '/includes/view_helpers.php';

$error = '';
if ($_SERVER['REQUEST_METHOD'] === 'POST') {
    verify_csrf_token();
    $name = trim((string)($_POST['full_name'] ?? ''));
    $email = strtolower(trim((string)($_POST['email'] ?? '')));
    $password = (string)($_POST['password'] ?? '');

    if ($name === '' || !filter_var($email, FILTER_VALIDATE_EMAIL) || strlen($password) < 8) {
        $error = 'اكتب الاسم وبريدًا صحيحًا وكلمة مرور من 8 أحرف على الأقل.';
    } else {
        try {
            $statement = $pdo->prepare('INSERT INTO users (full_name, email, password_hash) VALUES (?, ?, ?)');
            $statement->execute([$name, $email, password_hash($password, PASSWORD_DEFAULT)]);
            session_regenerate_id(true);
            $_SESSION['user_id'] = (int)$pdo->lastInsertId();
            $_SESSION['user_name'] = $name;
            header('Location: index.php');
            exit;
        } catch (PDOException $exception) {
            $error = $exception->getCode() === '23000' ? 'البريد الإلكتروني مستخدم بالفعل.' : 'تعذر إنشاء الحساب.';
        }
    }
}
?>
<!doctype html>
<html lang="en">
<head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>Create Account - FindIt</title><link rel="stylesheet" href="style.css"></head>
<body><?php render_nav(); ?><main class="auth-shell">
  <h1>Create your FindIt account</h1>
  <?php if ($error !== ''): ?><p class="error-banner"><?= e($error) ?></p><?php endif; ?>
  <form method="post">
    <input type="hidden" name="csrf_token" value="<?= e(csrf_token()) ?>">
    <label>Full name<input name="full_name" required maxlength="150" value="<?= e($_POST['full_name'] ?? '') ?>"></label>
    <label>Email<input type="email" name="email" required maxlength="255" value="<?= e($_POST['email'] ?? '') ?>"></label>
    <label>Password (at least 8 characters)<input type="password" name="password" required minlength="8" autocomplete="new-password"></label>
    <button type="submit">Create account</button>
  </form>
  <p>Already registered? <a href="login.php">Log in</a></p>
</main></body></html>
