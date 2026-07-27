namespace RentifyxAssetRegistry.Api.Messaging.Contracts;

// Published by identity-api's on-demand "republish status snapshot" admin endpoint (not tied to a
// per-user domain event) - backfills this repo's owner-status cache on cold start or resync.
public sealed record UserActiveSnapshotPayload(Guid UserId, DateTimeOffset OccurredAt);
