# Record History Partitioning

`record_history` is the hot history store for per-record audit trails. The default design keeps a single logical history dataset and scales it by provider-native partitioning instead of creating `{table}_history` tables for every business table.

## Relational providers

Use one logical table named `record_history`.

- PostgreSQL: native range partitioning on `occurred_at` with monthly child partitions and a `DEFAULT` partition.
- MySQL: native `RANGE COLUMNS(occurred_at)` partitioning with a catch-all `record_history_pmax` partition that can be split forward over time.
- SQL Server: partition function and partition scheme on `occurred_at` with monthly split boundaries.
- Oracle: range partitioning on `occurred_at` with monthly interval partitioning.
- Sqlite: no native partitioning path. Keep a single table with lean indexes and archive aggressively if volume grows.

Recommended relational query pattern:

- Always filter by `occurred_at` range when possible.
- Sort by `occurred_at DESC, id DESC`.
- Prefer keyset pagination over `OFFSET`.
- Filter by `partition_key`, `entity_type`, and `record_key` for per-record history lookups.

## Document and NoSQL providers

Keep the same `partition_key` semantics across stores:

- Format: `{tenant_id}|{entity_type}`
- If the record is not tenant-owned: `{entity_type}`

Recommended mapping by store:

- Cosmos DB: use `/partition_key` as the partition key.
- MongoDB: keep `partition_key` as a top-level field and prefer it as the shard key when sharding is enabled.
- DynamoDB: use `partition_key` as the partition key and `occurred_at#id` as the sort key.
- Elasticsearch/OpenSearch: keep `partition_key` as a filterable keyword field and route documents by `partition_key` when index routing is needed.

## Search stores

Elasticsearch and OpenSearch should be treated as read/search projections, not the canonical audit store.

- Source of truth: relational or document history store.
- Search projection: Elasticsearch/OpenSearch index fed asynchronously from canonical history.
- Recommended index naming: `record-history-YYYY.MM`
- Recommended routed filters: `partition_key`, `entity_type`, `record_key`, `occurred_at`

## Why not `{table}_history`

Per-table history tables look simple at first but become expensive over time:

- too many schema objects
- harder migrations and retention
- more complicated generic history APIs
- poorer portability across relational and document providers

Use one logical history dataset first, then scale it with native partitioning, archive policies, and projections.
