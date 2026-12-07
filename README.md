# FindIt — Lost & Found

A PHP and MySQL lost-and-found website. Users can create accounts, report lost or found items, browse reports, upload photos, and receive possible matches from a CLIP image-matching service.

## Run locally with XAMPP

1. Install [XAMPP](https://www.apachefriends.org/) with PHP, Apache, MySQL, and phpMyAdmin.
2. Clone or download this repository into `C:\xampp\htdocs\lost_found`.
3. Start **Apache** and **MySQL** in the XAMPP Control Panel.
4. Open phpMyAdmin at `http://localhost/phpmyadmin`, select **Import**, and import `database/lost_found_db.sql`.
5. Check `config/database.php`. The defaults target a local XAMPP MySQL account named `root` with an empty password.
6. Open `http://localhost/lost_found/` in a browser, register, and sign in.

The PHP app requires the `pdo_mysql`, `fileinfo`, `mbstring`, and `curl` extensions. Apache needs write access to `storage/uploads` so uploaded item photos can be saved.

## Image matching and persistent vector search

Image matching uses the CLIP model `openai/clip-vit-base-patch32` and Qdrant. On Windows:

1. Install Python 3.11.
2. Run `ai_service/start_ai.bat` and leave the service running while using the website. The script creates a virtual environment and installs CPU-only PyTorch and the service dependencies.
3. The first start downloads the CLIP model weights and can take a while.

The project stores different data in the right place:

- Original photos remain as files in `storage/uploads`.
- Report and photo metadata remain in MySQL (`reports` and `report_images`).
- CLIP embeddings and searchable metadata are stored in the Qdrant collection `findit_image_embeddings`, under `ai_service/data/qdrant`.

Qdrant runs in local persistent mode by default, so this setup does not need Docker or a separate database server. The local client uses memory while running, but its vector data is saved on disk and survives service restarts. The Qdrant data directory is blocked from Apache by `ai_service/data/.htaccess`. Generated vector data, model files, uploaded photos, and Python environments are excluded from Git.

### Index reports that already exist

New reports are indexed automatically when they are submitted. If the MySQL database already contains reports from before Qdrant was added, start the AI service and run this command from the project root in PowerShell:

```powershell
& C:\xampp\php\php.exe scripts\reindex_vectors.php
```

The script reads eligible photos and metadata from MySQL and indexes them in batches. It is safe to run again: each Qdrant point uses its existing photo ID, so it updates that point instead of creating duplicates.

### Use a separate Qdrant server (optional)

For a larger deployment, set `FINDIT_QDRANT_URL` before starting the AI service. Set `FINDIT_QDRANT_API_KEY` as well if the server requires authentication. The service then uses that Qdrant server instead of its local data directory. Run the reindex command above to send the existing MySQL photos to the new vector store.

## Main features

- Account registration and sign-in
- Lost and found reports with photo uploads
- Search and filter reports
- Suggested image matches and in-app notifications

The visual similarity score is a matching signal, not a calibrated probability that two reports refer to the same item. It can be adjusted with `FINDIT_AI_THRESHOLD` (default `68`).

## GitHub and running the app

This repository is public, so anyone can view and download its source code. GitHub does not run this PHP and MySQL application as a website. To try it, follow the XAMPP steps above, or deploy it to a server that supports PHP and MySQL.
