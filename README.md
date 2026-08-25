# Cardiac Telemetry Ingestion Pipeline

An event-driven service that ingests telemetry from implantable cardiac devices, buffers it through Kafka, and persists it to PostgreSQL for clinical access.

Built to explore how high-volume medical device data can be ingested reliably, where losing a reading is not an acceptable failure mode.

## Architecture

```
Device / API client
        │
        ▼
  POST /api/telemetry/ingest        ── returns 202 Accepted immediately
        │
        ▼
   Kafka producer                   ── idempotent, acks=all
        │
        ▼
   Kafka topic                      ── partitioned by DeviceId
        │
        ▼
   Background consumer              ── manual offset commit
        │
        ▼
   PostgreSQL                       ── EF Core, indexed on DeviceId and RecordedAt
```

## Tech stack

- .NET 9 / ASP.NET Core Web API
- Confluent.Kafka
- Entity Framework Core with Npgsql
- PostgreSQL 16
- Docker

## Design decisions

**Partitioned by DeviceId.** Kafka guarantees ordering within a partition, not across them. Using the device identifier as the message key means readings from a single device are always processed in the order they were recorded, which matters when interpreting a sequence of cardiac events. Ordering between different devices is irrelevant, so nothing is lost.

**Manual offset commits.** Auto-commit can acknowledge a message before it has been written to the database, so a crash at the wrong moment silently loses data. The consumer commits only after a successful write, giving at-least-once delivery. Duplicates are acceptable here; missing readings are not.

**Idempotent producer with acks=all.** Network retries can otherwise cause the same reading to be published twice. Enabling idempotence lets the broker discard duplicates, and requiring acknowledgement from all replicas means a single broker failure will not drop a message in flight.

**202 Accepted on ingest.** The device only needs confirmation that its reading was received, not that it has been persisted. Returning immediately after publishing to Kafka decouples device throughput from database latency, and lets the pipeline absorb bursts.

**DateTimeOffset rather than DateTime.** Devices report from different time zones. Storing an offset preserves the local context of a reading, which is relevant when a cardiac event is interpreted against a patient's day.

**Separate message and entity types.** `TelemetryMessage` is the wire format; `TelemetryReading` is the persisted record. The database key is assigned at ingest, not by the device, and the two can evolve independently.

## Running locally

Start the infrastructure:

```bash
docker run -d --name cardiac-db \
  -e POSTGRES_PASSWORD=devpassword -e POSTGRES_DB=cardiac \
  -p 5433:5432 postgres:16

docker run -d --name cardiac-kafka -p 9092:9092 apache/kafka:3.9.0
```

Apply migrations and run:

```bash
cd CardiacTelemetry
dotnet ef database update
dotnet run
```

The API listens on `http://localhost:5000`.

## Endpoints

| Method | Route | Purpose |
|---|---|---|
| POST | `/api/telemetry/ingest` | Publish a reading to Kafka (async) |
| POST | `/api/telemetry` | Write a reading directly (sync) |
| GET | `/api/telemetry` | Most recent 100 readings |
| GET | `/api/telemetry/{id}` | Single reading |
| GET | `/api/telemetry/device/{deviceId}` | All readings for one device |

Example:

```bash
curl -X POST http://localhost:5000/api/telemetry/ingest \
  -H "Content-Type: application/json" \
  -d '{
    "deviceId": "DEV-001",
    "patientId": "PAT-1001",
    "recordedAt": "2026-08-25T10:30:00Z",
    "heartRate": 72,
    "batteryPercentage": 88,
    "alertType": null
  }'
```

To see the pipeline absorb a failure, stop the application, publish several readings, then restart it. The consumer picks up the backlog and writes it to the database.

## Configuration

Connection strings and Kafka settings live in `appsettings.json`. Values committed here are local development defaults; in a deployed environment these would come from environment variables or a secrets store.

## Not yet implemented

- Anomaly detection on incoming readings
- Dead letter topic for messages that repeatedly fail to process
- Automated tests
- Docker Compose for one-command startup
