# Changelog

All notable changes to Starling packages will be documented in this file.

## [Unreleased]

## [v0.1.0] - 2026-12-01

### Added

- Added the `Starling` core package with generic candidates, candidate sets, eligibility, effective weights, controlled no-selection results, and optimistic-concurrency state contracts.
- Added deterministic Round Robin and Smooth Weighted Round Robin strategies with profile-and-scope state partitions.
- Added the process-local, thread-safe `InMemorySelectionStateStore` and an extensibility contract for distributed state stores.
- Added `Starling.DependencyInjection` with reusable modules, typed profiles, candidate resolvers, eligibility resolvers, weight resolvers, and dynamic strategy resolvers.
- Added a runnable ticket-assignment sample, multi-target test suites, NuGet package metadata, and package artwork.
- Added granular core and DI coverage gates at 100% line and branch coverage for every supported target framework, plus functional ticket-assignment tests for concurrent and no-candidate flows.
