# GeoLocation Service
[![Build and Test](https://github.com/frasermolyneux/geo-location/actions/workflows/build-and-test.yml/badge.svg)](https://github.com/frasermolyneux/geo-location/actions/workflows/build-and-test.yml)
[![Code Quality](https://github.com/frasermolyneux/geo-location/actions/workflows/codequality.yml/badge.svg)](https://github.com/frasermolyneux/geo-location/actions/workflows/codequality.yml)
[![Copilot Setup Steps](https://github.com/frasermolyneux/geo-location/actions/workflows/copilot-setup-steps.yml/badge.svg)](https://github.com/frasermolyneux/geo-location/actions/workflows/copilot-setup-steps.yml)
[![Dependabot Auto-Merge](https://github.com/frasermolyneux/geo-location/actions/workflows/dependabot-automerge.yml/badge.svg)](https://github.com/frasermolyneux/geo-location/actions/workflows/dependabot-automerge.yml)
[![Deploy Dev](https://github.com/frasermolyneux/geo-location/actions/workflows/deploy-dev.yml/badge.svg)](https://github.com/frasermolyneux/geo-location/actions/workflows/deploy-dev.yml)
[![Deploy Prd](https://github.com/frasermolyneux/geo-location/actions/workflows/deploy-prd.yml/badge.svg)](https://github.com/frasermolyneux/geo-location/actions/workflows/deploy-prd.yml)
[![Destroy Development](https://github.com/frasermolyneux/geo-location/actions/workflows/destroy-development.yml/badge.svg)](https://github.com/frasermolyneux/geo-location/actions/workflows/destroy-development.yml)
[![Destroy Environment](https://github.com/frasermolyneux/geo-location/actions/workflows/destroy-environment.yml/badge.svg)](https://github.com/frasermolyneux/geo-location/actions/workflows/destroy-environment.yml)
[![PR Controls](https://github.com/frasermolyneux/geo-location/actions/workflows/pr-controls.yml/badge.svg)](https://github.com/frasermolyneux/geo-location/actions/workflows/pr-controls.yml)
[![PR Verify](https://github.com/frasermolyneux/geo-location/actions/workflows/pr-verify.yml/badge.svg)](https://github.com/frasermolyneux/geo-location/actions/workflows/pr-verify.yml)
[![Release - Publish NuGet](https://github.com/frasermolyneux/geo-location/actions/workflows/release-publish-nuget.yml/badge.svg)](https://github.com/frasermolyneux/geo-location/actions/workflows/release-publish-nuget.yml)
[![Release - Version and Tag](https://github.com/frasermolyneux/geo-location/actions/workflows/release-version-and-tag.yml/badge.svg)](https://github.com/frasermolyneux/geo-location/actions/workflows/release-version-and-tag.yml)

## Documentation

* [API Versioning, APIM Routing & OpenAPI](docs/api-versioning-and-apim.md)
* [IP Intelligence](docs/ip-intelligence.md)
* [Testing with the GeoLocation API Client](docs/testing.md)
* [Manual Steps](docs/manual-steps.md)

## Overview

GeoLocation is a .NET 11 workload that fronts MaxMind lookups with an Entra-protected API and caches results in Azure Table Storage to reduce latency and cost. The API exposes two versioned endpoint groups:

- **v1.0**: Single/batch hostname/IP lookup, metadata deletion, and API info — cached permanently in the `geolocations` table
- **v1.1**: City and Insights lookups with typed DTOs and MaxMind Anonymizer support — cached in the `geolocationsv11` table (city: permanent, insights: configurable TTL)

Both versions enforce the `LookupApiUser` Entra role. An MVC web front end calls the API using API-key and Entra authentication, handles Cloudflare/X-Forwarded-For headers, and stores the user’s last lookup in session. The API serves its OpenAPI specs at runtime at `/openapi/v1.0.json` and `/openapi/v1.1.json`, and infrastructure is managed by Terraform under `terraform/`. Build versioning uses Nerdbank.GitVersioning.

The web app publishes a production sitemap at `/sitemap.xml`, linked from `/robots.txt`. Public landing pages use `www.geo-location.net` canonical URLs; address-specific lookup results request `noindex` without blocking crawlers from reading that directive. Non-production HTML requests `noindex` and does not advertise the production sitemap. These directives are not access controls.

The applications and tests target .NET 11. Published client and contract packages target .NET 10 and .NET 11; the package version line moves to 2.0 because .NET 9 assets are removed.

When provisioned, Development runs both applications on the workload-owned Linux B1 plan `asp-geo-location-dev-swedencentral-default`. Production keeps both applications on platform-hosting's shared `app_service_plans["default"]` plan.

## PR verification

Source events run [PR Verify](.github/workflows/pr-verify.yml). Label additions run [PR Controls](.github/workflows/pr-controls.yml), which calls PR Verify only for the two labels below. Label operations require an open, non-draft PR from this repository. Only the source build supplies the required `build-and-test` check. Control checks are prefixed with their caller (for example `Development deployment / build-and-test`), and branch pushes and deployment workflows use other build names.

| PR event | Workflow | Work |
| --- | --- | --- |
| `opened`, `synchronize`, `reopened`, `ready_for_review` | PR Verify | For non-drafts, build, test and report on the tested merge. On build success, plan Development by default. An active `deploy-dev` replaces that plan with a Development apply and API/Web deployment (not for Dependabot). An active `run-prd-plan` also plans Production. |
| Add `deploy-dev` | PR Controls | Build in the same run for its artifacts, then apply and deploy to Development only. No test report or Production plan. Dependabot PRs are excluded. |
| Add `run-prd-plan` | PR Controls | A checkout-free job with only `actions: read` verifies that the latest non-draft PR Verify `build-and-test` succeeded for the current head and exact tested merge, then plans Production only. No rebuild, test report, Development work or deployment, even with `deploy-dev` present. |
| Unrelated label, or any label added to a draft, closed or fork PR | PR Controls | Jobs skip; no runner starts. |
| Label removal | None | No run. |

The verifier waits up to 15 minutes for missing or pending source validation. A timeout, unsuccessful build or different tested merge blocks the plan; an older success cannot substitute. If the request timed out, remove and re-add `run-prd-plan` after the current build succeeds. Do not push an empty commit to request a plan.

To retry a label-requested Production plan, **re-run all PR Controls jobs**. GitHub [retains outputs from jobs that did not rerun](https://docs.github.com/en/actions/how-tos/manage-workflow-runs/re-run-workflows-and-jobs), so the plan rejects missing verification or verification from an earlier attempt.

After entering the Production slot, both source and label runs recheck the live PR before checkout or cloud authentication. The PR must still be open, non-draft and labelled `run-prd-plan`, with the same head and tested merge. Removing the label starts no run but blocks a waiting plan. If GitHub cannot confirm the request, the plan fails.

A newer source build can cancel an older source build, not a label build or an active Terraform or deployment job. PR Verify queues its stateful jobs in the existing Development and Production groups with `queue: max`. Scheduled, manual and push workflows retain their existing queue policies.

Development is ephemeral. [Destroy Development](.github/workflows/destroy-development.yml) is scheduled daily at 23:25 UTC. A plan does not restore it, and scheduled [Deploy Prd](.github/workflows/deploy-prd.yml) maintenance skips Development. Use [Deploy Dev](.github/workflows/deploy-dev.yml) for an intentional manual deployment.

## NuGet Packages

| Package                                                                                                 | Latest                                                                                                                                              | Description                                                                                             |
| ------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------- |
| [`MX.GeoLocation.Abstractions.V1`](https://www.nuget.org/packages/MX.GeoLocation.Abstractions.V1)       | [![NuGet](https://img.shields.io/nuget/v/MX.GeoLocation.Abstractions.V1.svg)](https://www.nuget.org/packages/MX.GeoLocation.Abstractions.V1/)       | Interfaces and models for the GeoLocation API                                                           |
| [`MX.GeoLocation.Api.Client.V1`](https://www.nuget.org/packages/MX.GeoLocation.Api.Client.V1)           | [![NuGet](https://img.shields.io/nuget/v/MX.GeoLocation.Api.Client.V1.svg)](https://www.nuget.org/packages/MX.GeoLocation.Api.Client.V1/)           | Typed HTTP client with DI registration via AddGeoLocationApiClient()                                    |
| [`MX.GeoLocation.Api.Client.Testing`](https://www.nuget.org/packages/MX.GeoLocation.Api.Client.Testing) | [![NuGet](https://img.shields.io/nuget/v/MX.GeoLocation.Api.Client.Testing.svg)](https://www.nuget.org/packages/MX.GeoLocation.Api.Client.Testing/) | In-memory fakes and DTO factory helpers for consumer test projects; see [testing docs](docs/testing.md) |

## Contributing

Please read the [contributing](CONTRIBUTING.md) guidance; this is a learning and development project.

## Security

Please read the [security](SECURITY.md) guidance; I am always open to security feedback through email or opening an issue.
