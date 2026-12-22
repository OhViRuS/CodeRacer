# Observability: Prometheus, Grafana & Alerts

`docker-compose.monitoring.yml` runs the full CodeRacer app together with PostgreSQL, Prometheus, Blackbox Exporter, and Grafana. Every datasource, dashboard panel, and alert rule is provisioned from files in `monitoring/`, so any team member gets the exact same setup with one command.

## Start the monitoring stack

From the repository root (requires Docker Desktop), first set a local PostgreSQL password in an uncommitted `.env` file (already in `.gitignore`) or in your shell environment, then start the stack:

```pwsh
# Option 1: create an uncommitted .env file once
Set-Content -Path .env -Value 'POSTGRES_PASSWORD=<choose a local password>'

# Option 2: or set it only in the current terminal
# $env:POSTGRES_PASSWORD = '<choose a local password>'

docker compose -f docker-compose.monitoring.yml up --build -d
```

| Service | Address | What to open |
| --- | --- | --- |
| **CodeRacer** | http://127.0.0.1:10000 | The web app (`/health/live`, `/health/ready`, `/metrics`) |
| **Grafana** | http://127.0.0.1:3000 | Opens straight into the **CodeRacer Observability** dashboard |
| **Prometheus** | http://127.0.0.1:9090 | **Status -> Target health** and **Alerts** tab |

To stop and clean up containers and volumes:

```pwsh
docker compose -f docker-compose.monitoring.yml down -v
```

> Anonymous admin access in Grafana is strictly for local demos and development, and all published ports are bound to `127.0.0.1` so other devices on the same Wi-Fi cannot reach them. Never expose unauthenticated Grafana or `/metrics` in production.

## Dashboard panels (`monitoring/grafana/dashboards/coderacer.json`)

HTTP traffic, latency, and error-rate panels (and alerts) exclude `/metrics`, `/health/*`, and `/hubs/*` so Prometheus scrapes, readiness probes, and long-lived SignalR WebSocket connections do not skew user traffic or latency percentiles.

| Panel | Question it answers | Metric / query source |
| --- | --- | --- |
| **Readiness (`/health/ready`)** | Can the app reach and query PostgreSQL with all migrations applied? | `probe_success{job="coderacer-readiness"}` via Blackbox Exporter |
| **Requests / sec** | Is traffic reaching the API right now? | `http_server_request_duration_seconds_count` (excluding `/metrics`, `/health/*`, `/hubs/*`) |
| **p95 Latency** | Is the app slow for users? | `histogram_quantile(0.95, ...)` on `http_server_request_duration_seconds_bucket` |
| **5xx Error Rate** | Are requests failing with server errors? | 5xx share of `http_server_request_duration_seconds_count` |
| **Active Lobbies** | How many multiplayer lobbies are currently open? | `sum(coderacer_lobbies_active) or vector(0)` (`UpDownCounter`) |
| **Saved Race Results** | How many completed races have been persisted since the app started? | `sum(coderacer_race_results_saved_total) or vector(0)` (`Counter`, resets on app restart) |
| **HTTP Requests by Route & Status** | Which endpoints are being hit and returning errors? | `http_server_request_duration_seconds_count` grouped by `http_route` and status |
| **HTTP Latency Percentiles (p50 / p95)** | How does typical vs tail latency behave over time? | Histogram quantiles (`0.50`, `0.95`) |
| **CodeRacer Activity** | Are players starting and finishing races across languages? | `coderacer_races_started_total`, `coderacer_races_finished_total`, `coderacer_race_results_saved_total` |
| **Active Prometheus Alerts** | Which alerts are currently `PENDING` or `FIRING`? | `ALERTS{alertstate=~"pending|firing"}` |

## Alert rules (`monitoring/prometheus/alerts.yml`)

Prometheus evaluates all rules every 5 seconds:

- **`CodeRacerReadinessFailing`** (`critical`): `/health/ready` does not return HTTP 200 for 20 seconds.
- **`CodeRacerDown`** (`critical`): Prometheus cannot scrape `/metrics` (`up == 0`) for 20 seconds.
- **`CodeRacerHighErrorRate`** (`warning`): HTTP 5xx responses exceed 5% of requests over 1 minute for 30 seconds.
- **`CodeRacerSlowRequests`** (`warning`): HTTP p95 latency exceeds 1 second over 1 minute for 30 seconds.

### Triggering an alert live (demo flow)

1. Open **Grafana** (`http://localhost:3000`) and **Prometheus Alerts** (`http://localhost:9090/alerts`).
2. Stop the database container while keeping the app running:

   ```pwsh
   docker compose -f docker-compose.monitoring.yml stop db
   ```

3. Notice that `/health/live` still returns `200 Healthy` (the process is alive), while `/health/ready` returns `503 Unhealthy`.
4. Within ~5 seconds, the **Readiness** panel turns red (`UNHEALTHY`) and `CodeRacerReadinessFailing` enters `PENDING`; after 20 seconds it switches to **`FIRING`**.
5. Start the database again and watch it recover within seconds:

   ```pwsh
   docker compose -f docker-compose.monitoring.yml start db
   ```
