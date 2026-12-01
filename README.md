# Starling

![Starling logo](assets/icon-full.png)

Starling will be an extensible, infrastructure-agnostic .NET load-balancing engine.

It will select the most suitable target for any unit of work without assuming HTTP,
queues, persistence, hosting, dependency injection, or a specific definition of load.
Applications will own execution and persistence; Starling will own only the selection decision.

## Status

The repository is initialized as a project scaffold. No .NET projects or runtime logic exist yet.

## Intended direction

- Generic targets, workloads, and selection context.
- Pluggable strategies such as round-robin and weighted round-robin.
- Consumer-provided eligibility, availability, capacity, and load semantics.
- No required infrastructure dependencies.

## Repository layout

- `src/` — future library source projects.
- `tests/` — future test projects.
- `samples/` — future usage samples.
- `benchmarks/` — future performance benchmarks.
- `docs/` — project documentation.
- `assets/` — NuGet and repository artwork.

## Assets

- `assets/icon.png` — 128 × 128 transparent PNG for `PackageIcon` in future NuGet packages.
- `assets/icon-full.png` — original 1254 × 1254 transparent artwork without reduction.

## License

MIT. See [LICENSE](LICENSE).
