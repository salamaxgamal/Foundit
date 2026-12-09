# Foundit

Foundit is a bilingual lost-and-found app. It connects lost and found reports with multilingual text matching and optional photo matching.

## Run locally

### Requirements

- Docker Desktop with Docker Compose.
- On Windows, Docker Desktop must use Linux containers.

### Configure the local environment

Create a local environment file from the example:

Windows PowerShell:

    Copy-Item .env.example .env
    notepad .env

macOS or Linux:

    cp .env.example .env
    nano .env

Set MYSQL_ROOT_PASSWORD to a local database password and JWT_KEY to a random secret of at least 32 characters. Keep .env private; it is excluded from Git.

### Start the app

On Windows, open Start-Foundit.cmd from the project folder. It builds the containers and opens the site when the services are ready.

On macOS or Linux, run this from the project folder:

    docker compose up -d --build --wait --wait-timeout 3600

The first run downloads the container images and local text and image models, so it can take a while. Open http://localhost:8080 when startup finishes.

### Stop the app

Run this in the project folder:

    docker compose down

The data folder keeps the local database, uploaded photos, and downloaded models between runs. Keep it if you want to retain local test data.

## Services

- web/ — browser interface and nginx API proxy.
- api/ — .NET 8 API, accounts, reports, and matching jobs.
- ai/ — Python text and image matching services.
- database/ — initial MySQL schema.

The site runs on port 8080. The API and AI health checks are available at ports 5000 and 8001. All published ports bind to the local machine.