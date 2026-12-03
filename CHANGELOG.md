# Changelog

All notable changes to Starling packages will be documented in this file.

## [Unreleased]

### Added

- Added generic candidate evaluation with capacity, priority, metrics, and affinity-key resolvers.
- Added Round Robin, Smooth Weighted Round Robin, Random, Weighted Random, Priority Failover, Rendezvous Hash, Consistent Hash, Least Active, Least Load, Power of Two Choices, and Adaptive Least Load strategies.
- Added DI defaults and extension points for random sources, priority, metrics, and selection keys.
- Added granular 100% line-and-branch coverage gates for all supported frameworks, plus end-to-end ticket-assignment workflows for distribution, affinity, health routing, failover, and no-selection outcomes.
- Expanded the runnable ticket sample with capacity, sticky-affinity, health-aware, and priority-failover profiles.
- Added provider-neutral selection telemetry sinks with success, no-target, faulted, and cancelled outcomes, duration, evaluated snapshots, and profile-scoped DI registration.
- Added the eligible-membership snapshot identifier to selection telemetry so adapters can recognize dynamic candidate changes.
- Added a .NET 10 Zoorce Web UI dashboard sample that projects provider-neutral telemetry into live balance map, traffic, candidates, events, and alerts views over Server-Sent Events.
- Added optional Redis, PangoLease, and CrowCast adapters for horizontally scaled Starling deployments without coupling Core to infrastructure configuration.
- Added Redis-backed integration coverage for distributed state and PangoLease capacity, CrowCast host delivery coverage, and functional execution of both samples.
