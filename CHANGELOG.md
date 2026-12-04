# Changelog

All notable changes to Starling packages will be documented in this file.

## [Unreleased]

No changes yet.

## [v1.0.3] - 2026-12-03

### Changed

- Changed the published NuGet IDs to the unreserved `StarlingBalancer`, `StarlingBalancer.DependencyInjection`, `StarlingBalancer.Redis`, `StarlingBalancer.PangoLease`, `StarlingBalancer.CrowCast`, `StarlingBalancer.Retries`, `StarlingBalancer.Retries.Redis`, `StarlingBalancer.Retries.PangoLease`, and `StarlingBalancer.Retries.CrowCast` names. Namespaces, assemblies, and public APIs remain under `Starling`.

### Fixed

- Reissued the Starling package set at `1.0.3` after the `1.0.2` NuGet package versions remained reserved without becoming publicly available.
- Separated primary package publication from symbol publication so package pushes do not implicitly race the symbol endpoint.

## [v1.0.2] - 2026-12-03

### Changed

- Reissued the Starling package set at `1.0.2` after the `1.0.1` NuGet publication was consumed by the feed without becoming publicly available.

## [v1.0.1] - 2026-12-03

### Changed

- Renamed the core NuGet package from `Starling` to `Starling.Balancer` and updated package installation documentation and badges.

### Fixed

- Isolated Redis integration test state per target framework so net8.0, net9.0, and net10.0 runs can execute concurrently without claiming each other's retry work.

## [v1.0.0] - 2026-12-03

### Added

- Added the infrastructure-agnostic Starling selection engine with typed candidates, scopes, weights, priorities, metrics, affinity keys, and extensible evaluation resolvers.
- Added Round Robin, Smooth Weighted Round Robin, Random, Weighted Random, Priority Failover, Rendezvous Hash, Consistent Hash, Least Active, Least Load, Power of Two Choices, and Adaptive Least Load strategies.
- Added DI-first profile registration with reusable modules, profile-scoped resolvers, strategy selection, telemetry sinks, and custom state stores.
- Added provider-neutral selection telemetry with selected, no-target, faulted, and cancelled outcomes, immutable evaluated snapshots, and dynamic-membership snapshot identifiers.
- Added the Redis, PangoLease, and CrowCast adapters for cross-process state, candidate-capacity reservations, fencing tokens, and advisory cache invalidation.
- Added the opt-in `Starling.Retries` extension with profile-scoped handlers, durable idempotent dispatch, retry policies, dead-letter transitions, execution telemetry, and dynamic candidate recovery.
- Added Redis, PangoLease, and CrowCast retry adapters for atomic cross-instance claims, execution-scoped capacity reservations, and peer wake notifications.
- Added runnable Tickets, Retries, and Dashboard samples, including a live balance-map projection for host-side observability.
- Added integration and functional coverage for Redis coordination, PangoLease capacity, CrowCast delivery, dynamic retries, and complete sample workflows.
- Added release packaging for `net8.0`, `net9.0`, and `net10.0`, including README, hero artwork, NuGet icon, symbol packages, and 100% line-and-branch coverage gates.

### Fixed

- Prevented stale in-memory retry claims from completing or rescheduling a newer owner after lease expiry.
- Coalesced concurrent retry wake signals without overflowing the bounded semaphore.
- Prevented successful retry commits after a PangoLease reservation has been revoked.
