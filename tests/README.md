# SENTINEL Tests

Test projects will be added alongside the first executable application projects.

Planned coverage:
- Unit tests for domain rules, authorization policies, and delivery state transitions.
- Integration tests for API endpoints and database transactions.
- Resilience tests for restarts, disconnected clients, retries, duplicate submissions, and disk-full behavior.

Tests must verify that a message is never reported as durably accepted before its database transaction commits.
