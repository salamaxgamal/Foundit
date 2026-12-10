# Foundit

A bilingual lost-and-found platform that helps people reconnect missing items with their owners through multilingual semantic matching and optional photo similarity.

![Foundit home page](docs/screens/landing.jpg)

Foundit provides an Arabic and English interface for publishing lost or found reports, browsing items, reviewing suggested matches, and coordinating a return.

## Main objectives

- Make lost-and-found reports easy to publish and browse in Arabic and English.
- Help people discover potentially related reports through descriptions, location, and optional photos.
- Keep report ownership, claims, messages, notifications, and administration in one platform.
- Provide a reproducible local setup with Docker Compose.

## Features

- Arabic and English user interface
- Lost and found reports with optional photos and location
- Multilingual text similarity powered by Sentence Transformers
- Optional CLIP image comparison when both reports include photos
- Persistent matching queue with retry after service interruptions
- Account profiles, messages, notifications, and an administration dashboard
- Docker Compose setup for the web app, API, AI service, and MySQL database

**Stack:** HTML, CSS, and JavaScript · ASP.NET Core .NET 8 · Python · MySQL 8 · Docker Compose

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
## Run locally

### Get the source

~~~sh
git clone https://github.com/salamaxgamal/Foundit.git
cd Foundit
~~~

Requirements: Docker Desktop with Linux containers on Windows, or Docker Engine and Docker Compose on Linux or macOS.

1. Copy `.env.example` to `.env`.
2. Set unique values for `MYSQL_ROOT_PASSWORD` and `JWT_KEY` in `.env`. Use a JWT key of at least 32 characters. Keep `.env` private; it is excluded from Git.
3. Start the application:

   **Windows** — run `Start-Foundit.cmd`.

   **Linux or macOS** — run:

   ```sh
   docker compose up -d --build --wait --wait-timeout 3600
   ```

4. Open [http://localhost:8080](http://localhost:8080).

The first run downloads the container images and pretrained text and image models. The model files are cached locally under `data/models`.

To stop the services, run `docker compose down`. MySQL, uploads, model files, and the visual search index are stored under `data/` and remain available across restarts.

## Usage examples

- Browse public reports without signing in.
- Create an account to publish a lost or found report. Add a clear description; photos and location are optional.
- Review suggested matches and their similarity reasons before opening a claim.
- Use the match conversation to coordinate with the other report owner. The finder can confirm the return after handover.
- Register with the configured ADMIN_EMAIL to access the administration dashboard.

Check the public activity endpoint from a terminal:

~~~sh
curl http://localhost:8080/api/stats/public
~~~

## Matching

The .NET API queues new reports for comparison with open reports of the opposite type. The Python service compares titles and descriptions with a multilingual Sentence Transformers model. Matching location text adds a small bonus. When both reports include photos, CLIP contributes to the score. A text similarity threshold is applied before the image contribution. The score is a review aid, not a guarantee that two reports refer to the same item.

The separate visual search endpoint uses CLIP and FAISS. Models run locally; the application does not require an external AI API key.

## Technologies used

| Area | Technologies |
| --- | --- |
| Web interface | HTML, CSS, JavaScript, Nginx |
| API | ASP.NET Core 8, Entity Framework Core, JWT authentication |
| AI matching | Python 3.11, FastAPI, Sentence Transformers, PyTorch CPU, CLIP, FAISS |
| Database | MySQL 8 |
| Local deployment | Docker Engine or Docker Desktop, Docker Compose |

The web client uses browser-native JavaScript and has no npm dependency tree.

## Configuration

`.env.example` lists the supported environment variables:

| Variable | Purpose |
| --- | --- |
| `MYSQL_ROOT_PASSWORD` | Local MySQL root password; required by Compose |
| `JWT_KEY` | JWT signing key; required by Compose and must be at least 32 characters |
| `ADMIN_EMAIL` | Email address granted access to the admin dashboard |
| `TEXT_MODEL_ID` | Multilingual Sentence Transformers model identifier |
| `TEXT_MATCH_THRESHOLD` | Minimum text similarity threshold, from `0` to `1` |

The default text threshold is `0.55`. Register an account with the configured `ADMIN_EMAIL` to access the administration dashboard.

The web app is available at port `8080`, the API health endpoint at `5000/healthz`, the AI health endpoint at `8001/healthz`, and MySQL at `3307`. Compose binds these ports to loopback for local development.

## Dependencies

Python dependencies are pinned in ai/requirements.txt: FastAPI 0.115.6, Uvicorn 0.34.0, Sentence Transformers 3.4.1, FAISS CPU 1.9.0.post1, Pillow 11.1.0, python-multipart 0.0.20, and NumPy 1.26.4. The AI image installs PyTorch CPU 2.15.0 from ai/Dockerfile.

The API targets .NET 8 and pins Pomelo.EntityFrameworkCore.MySql 8.0.3, Microsoft.AspNetCore.Authentication.JwtBearer 8.0.34, and BCrypt.Net-Next 4.0.3 in api/Foundit.Api.csproj. MySQL uses the mysql:8 image. Nginx serves the static web client.

## Project structure

```text
web/       Arabic and English interface, static assets, and nginx configuration
api/       .NET 8 API, authentication, matching queue, and data access
ai/        Python semantic and image matching services
database/  MySQL schema imported on first startup
docs/      Application screenshots and demonstration notes
```

The API creates the additive tables in `api/Data/features.sql` at startup. On a fresh database, MySQL imports `database/lost_found_db.sql`.

## Screenshots

| Browse reports | Suggested matches |
| --- | --- |
| ![Browse reports](docs/screens/browse-results.jpg) | ![Suggested matches](docs/screens/matches.jpg) |
| Report details | Administration dashboard |
| ![Report details](docs/screens/item-details.jpg) | ![Administration dashboard](docs/screens/admin-dashboard.jpg) |

For Windows startup details, see the [Arabic operating guide](تشغيل.md). See [demonstration notes](docs/PRESENTATION_NOTES.md) for a walkthrough of the main flows.

## Release notes

### Complete Project Replacement - New Version

This repository snapshot contains the Foundit application described above. No version number or release date is assigned here; consult Git history for dated changes.

## Future improvements

Potential follow-up work includes automated tests for authentication and matching flows, monitoring for background jobs and model readiness, and an evaluation dataset for measuring match quality. These are suggestions, not currently implemented features.
