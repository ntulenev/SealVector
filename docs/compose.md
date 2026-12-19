# Run the sports demo with Docker Compose

Use Docker with Linux containers and Compose v2 or newer. From the repository root, stop
any local Playground using port 5274 and make sure port 3000 is available.

```sh
docker compose up -d --build
```

The first build downloads .NET dependencies and container images. Search then runs
on local examples without an API key. Only the Playground and Grafana publish ports,
both on IPv4 loopback. Grafana allows anonymous viewing. Use a trusted development machine.

1. Open [Sports search](http://127.0.0.1:5274). Search for **Man Utd** in both ranking modes.
2. Open [Search telemetry](http://127.0.0.1:3000/d/seal-search/search). Allow a few seconds
   for the first scrape and another scrape for the rolling rate. Empty panels are normal
   before the first search. Repeat queries to move the charts.
3. Try **Man Un**. The offline provider declines the uncaptured label. **Failed** increases.
   Replay consumes zero tokens. Only reuse of a live embedding counts as a live cache hit.
4. To check both paths, run `pwsh -File build/verify-compose.ps1` against this default stack.
   It verifies offline mode, submits the three searches and queries each panel through
   the Grafana data source. It leaves the demo running.

```mermaid
flowchart LR
    Browser -->|5274| Playground
    Playground -->|OTLP gRPC| Collector
    Collector -->|Span counts| Logs
    Prometheus -->|Scrape metrics| Collector
    Grafana -->|PromQL| Prometheus
    Browser -->|3000| Grafana
```

The dashboard uses process counters, rates over one minute and cumulative duration means.
Restarting the Playground resets counters. The collector logs trace batches without a
trace store. Run `docker compose logs collector` to see the span counts.
[MeasuredSearch](../src/Playground/Hosting/MeasuredSearch.cs) tags the search mode and
cache status. Labels, vectors and filter values stay out of those signals.

## Optional paid mode

Set `OPENAI_API_KEY` in your shell. Set `ENABLE_REVIEW=true` only if you also want
chat review in **Resolution**. Use both Compose files for live mode.

```sh
docker compose -f compose.yaml -f compose.live.yaml up -d --build
```

The override passes the key to the Playground container at runtime. People with Docker
access can inspect its environment. Keep rendered Compose configuration and keys private.
Uncaptured text may go to OpenAI. **Request AI review** explicitly sends a label,
attributes and eligible candidates. Repeat **Man Un** to compare a live call with a cache hit.
Use the base command alone to recreate the offline Playground.

## Stop the demo

```sh
docker compose down -v
```

This removes the project's containers, network and anonymous volumes. The Playground
keeps changes in memory. Restarting it restores the sports fixtures.
