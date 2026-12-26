---
paths:
  - "**/{Contracts,Dtos,DTOs,Events,IntegrationEvents,Messages}/**/*.cs"
  - "**/*{Dto,Request,Response,Event,Message,Contract}.cs"
---

<!-- be-dotnet rules v3 (2026-12-26): contracts. Installed by /be-dotnet:rules; edit the paths above to where this project keeps its request/response DTOs and published events. -->

# Contract evolution

Severity tags as in the core .NET rules: **blocker**, **major**, **minor**, **nit**. The codebase wins where it consistently does otherwise. A contract is anything another process reads: a request or response body, a published event or message, a shared library type.

- A breaking change goes in three releases: add the new shape beside the old, move every consumer, then remove the old one. Never rename or retype in place: old and new versions run side by side during a rollout. *blocker*
- Breaking means: a member removed, renamed or retyped; nullable to required; a new required request member; a narrowed range or format; an enum member removed or renumbered. *blocker*
- Published events and messages are additive only; a consumer ignores unknown members and handles an unknown enum value without throwing, because old messages stay in queues. *major*
- Enums cross the wire as strings, with an explicit name per member: a number changes its meaning when a member is inserted. *minor*
- `PUT` replaces the whole resource: every member is required, none defaults, and `null` never means "leave unchanged"; partial updates are `PATCH`. *major*
- Values with meaning (ids, money, codes) are typed, not bare primitives, where the project already has such types. *minor*
- A member hidden from the response is hidden from filtering and sorting too, or a caller finds its value by trying. *major*
- The contract change lands with its OpenAPI or schema change and a test that pins the serialized shape. *major*
