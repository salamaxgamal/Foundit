<?php
declare(strict_types=1);

// XAMPP usually uses root with an empty password on a local development install.
// Update these values if your MySQL account is configured differently.
$dbHost = '127.0.0.1';
$dbName = 'lost_found_db';
$dbUser = 'root';
$dbPass = '';

$dsn = "mysql:host={$dbHost};dbname={$dbName};charset=utf8mb4";

try {
    $pdo = new PDO($dsn, $dbUser, $dbPass, [
        PDO::ATTR_ERRMODE => PDO::ERRMODE_EXCEPTION,
        PDO::ATTR_DEFAULT_FETCH_MODE => PDO::FETCH_ASSOC,
        PDO::ATTR_EMULATE_PREPARES => false,
    ]);
} catch (PDOException $exception) {
    http_response_code(500);
    exit('تعذر الاتصال بقاعدة البيانات. راجع إعدادات config/database.php وتشغيل MySQL في XAMPP.');
}
