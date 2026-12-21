# geo-location

.NET 11 GeoLocation service with an Entra-protected API, MVC web application, published API client packages targeting .NET 10 and .NET 11, integration tests, and Azure infrastructure in Terraform.

Follow the shared [delivery workflow](https://github.com/frasermolyneux/.github/blob/main/docs/delivery-workflow.md). Repository-specific constraints are listed below.

## Locations

- Solution: `src/MX.GeoLocation.slnx`
- Applications: `src/MX.GeoLocation.Api.V1`, `src/MX.GeoLocation.Web`
- Packages: `src/MX.GeoLocation.Abstractions.V1`, `src/MX.GeoLocation.Api.Client.V1`, `src/MX.GeoLocation.Api.Client.Testing`
- Unit and integration tests: matching projects under `src/`
- Infrastructure: `terraform/`
- Architecture and operations: `docs/`

## Commands

```pwsh
dotnet build src/MX.GeoLocation.slnx
dotnet test src/MX.GeoLocation.slnx --filter "FullyQualifiedName!~IntegrationTests"
dotnet test src/MX.GeoLocation.slnx --filter "FullyQualifiedName~MyTestClass.MyTestMethod"
dotnet format src/MX.GeoLocation.slnx --verify-no-changes
terraform -chdir=terraform fmt -check -recursive
```

## Constraints

- Preserve the v1.0 and v1.1 HTTP, DTO, client, testing-helper, OpenAPI, and APIM routing contracts.
- Keep Entra authorization and the `LookupApiUser` role on protected endpoints; retain only documented anonymous endpoints.
- Do not weaken hostname/local-address validation, batch limits, cache semantics, secret handling, or forwarded-header trust configuration.
- OpenAPI documents are generated at runtime; do not create source-controlled generated specifications.
- Package identities, target frameworks, and NBGV behavior in `version.json` are release boundaries.
- Commit each root's `.terraform-version` and `.terraform.lock.hcl`. Select the exact root CLI pin before invoking Terraform; normal initialization uses `-lockfile=readonly`. Regenerate provider selections only in a reviewed dependency-update PR; never commit state, plans, or `.terraform/`.
- Do not publish packages, deploy applications, apply Terraform, or run state-backed plans during validation.
- Preserve the [PR verification event matrix](README.md#pr-verification). Only PR Verify source events may publish `build-and-test`. PR Controls calls PR Verify only for a verified `run-prd-plan` or eligible `deploy-dev` addition on an open, non-draft, same-repository PR. The `run-prd-plan` verifier is checkout-free with job-only `actions: read` and must not rebuild, report or deploy. Keep `deploy-dev` artifacts in the same run, pass only required named secrets rather than `inherit`, and use `queue: max` without cancellation for stateful PR jobs.
- Require verification from the current PR Controls attempt for label-requested Production plans (re-run all jobs to retry). In the Production slot, both source and label runs must confirm the live PR is open, non-draft and still labelled `run-prd-plan` for the same head and tested merge before checkout or cloud authentication.
- Development is ephemeral: check the latest scheduled teardown and subsequent deployments before treating absence as a fault. Scheduled Production maintenance skips Development.

## Documentation

- [API versioning, APIM, and OpenAPI](docs/api-versioning-and-apim.md)
- [IP intelligence](docs/ip-intelligence.md)
- [Client testing helpers](docs/testing.md)
- [Manual configuration](docs/manual-steps.md)


CI-only main pushes are excluded by deployment push-path filters before workflow concurrency; they do not enqueue or displace cloud/backend deployments. Automatic deployment requires a change to the workload inputs already declared by the deployment filters; scheduled maintenance and explicit workflow dispatch retain their existing behavior. A deployment-workflow-only change requires explicit dispatch to exercise cloud operations.
