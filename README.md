# Foundit

A bilingual lost-and-found platform that helps people report missing items, find similar reports, and reconnect belongings with their owners.

Foundit combines multilingual text matching with optional photo matching. Match suggestions are evidence for people to review; users compare the reports and decide whether to contact one another.

## What the app supports

- Arabic and English interface.
- Accounts, profiles, and user preferences.
- Lost and found reports with optional photos.
- Search and filters for browsing reports.
- Multilingual text matching and optional image matching.
- Match review, recovery claims, and in-app conversations.
- Notifications and confirmation when an item is returned.

## Architecture

```mermaid
flowchart LR
  people[People] --> web[Web app<br/>HTML, CSS, JavaScript, Nginx]
  web -->|API requests| api[API<br/>.NET 8]
  api --> db[(MySQL 8)]
  api -->|Matching jobs| ai[Matching services<br/>Python]
  ai --> models[Local model cache<br/>and FAISS index]
  api --> uploads[Local photo storage]
  ai -->|Read-only photos| uploads
```

The services run together with Docker Compose. The API stores reports and user data in MySQL, while the Python services produce text and photo matching suggestions.

## Run locally

### Requirements

- Docker Desktop with Docker Compose.
- On Windows, use Linux containers in Docker Desktop.

### Configure

Create a local environment file from the example:

**Windows PowerShell**

```powershell
Copy-Item .env.example .env
notepad .env
```

**macOS or Linux**

```bash
cp .env.example .env
```

Set these required values in `.env`:

- `MYSQL_ROOT_PASSWORD` — a local MySQL password.
- `JWT_KEY` — a random secret of at least 32 characters.

Optional settings, including the administrator email and matching model, are listed in `.env.example`. Keep `.env` private; Git ignores it.

### Start

On Windows, run `Start-Foundit.cmd` from the project folder.

On macOS or Linux, run:

```bash
docker compose up -d --build --wait --wait-timeout 3600
```

Open [http://localhost:8080](http://localhost:8080) after the services start. The first run downloads container images and local matching models, so it may take a while.

### Stop

```bash
docker compose down
```

This stops the services and keeps local data for the next run.

## Local services

| Service | Role | Local address |
| --- | --- | --- |
| Web | Browser interface and Nginx API proxy | `http://localhost:8080` |
| API | Accounts, reports, claims, and matching jobs | `http://localhost:5000` |
| AI | Text and photo matching services | `http://localhost:8001` |
| MySQL | Application database | `localhost:3307` |

Published ports bind to the local machine. The `data/` directory keeps the database, uploaded photos, model downloads, and matching index between runs.

## Repository layout

```text
ai/         Python matching services
api/        .NET 8 API
database/   Initial MySQL schema
web/        Browser interface and Nginx configuration
data/       Local database, uploads, models, and index
```
