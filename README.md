# FindIt — Lost & Found

A PHP and MySQL lost-and-found website. Users can create accounts, report lost or found items, browse reports, upload photos, and view possible image matches from a local AI service.

## Run locally with XAMPP

1. Install [XAMPP](https://www.apachefriends.org/) with PHP, Apache, MySQL, and phpMyAdmin.
2. Clone or download this repository into `C:\xampp\htdocs\lost_found`.
3. Start **Apache** and **MySQL** in the XAMPP Control Panel.
4. Open phpMyAdmin at `http://localhost/phpmyadmin`, select the **Import** tab, and import `database/lost_found_db.sql`. It creates the `lost_found_db` database and tables.
5. Check `config/database.php`. Its default settings are for a local XAMPP MySQL account named `root` with an empty password. Update them if your local setup differs.
6. Open `http://localhost/lost_found/` in a browser, register, and sign in.

The PHP app requires the `pdo_mysql`, `fileinfo`, `mbstring`, and `curl` extensions. Apache also needs write access to `storage/uploads` so item photos can be saved.

## Optional: image matching service

The PHP website works without the AI service; image matching needs the local Python service too.

1. Install Python 3.11 or newer.
2. On Windows, run `ai_service/start_ai.bat`. It creates a virtual environment and installs the required packages, including CPU-only PyTorch.
3. Leave the service running while using the website. On its first start it downloads the CLIP model and may take a while.

The service uses `openai/clip-vit-base-patch32` to compare images. Its similarity score is a visual matching signal, not a calibrated probability that two reports refer to the same item.

## Main features

- Account registration and sign-in
- Lost and found reports with photo uploads
- Search and filter reports
- Suggested image matches and in-app notifications

## GitHub and running the app

This repository is public, so anyone can view and download its source code. GitHub does not run this PHP and MySQL application as a website. To try it, follow the XAMPP steps above, or deploy it to a server that supports PHP and MySQL.
