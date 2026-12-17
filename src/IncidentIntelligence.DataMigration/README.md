# IncidentIntelligence.DataMigration

This .NET 10 console utility validates the existing SQLite source and the PostgreSQL target. Validation-only is the default; data insertion requires the explicit `--transfer` argument.

## Configuration

Set these environment variables before running:

- `SQLITE_SOURCE_PATH`: absolute path to the SQLite database. The utility opens it in SQLite read-only mode.
- `SUPABASE_POSTGRES_CONNECTION_STRING`: PostgreSQL connection string. Keep it in an environment/secret store; the utility does not print it or read it from a file.

The utility does not start the API, run EF migrations, initialize support knowledge, or load CSV files. KB article import is handled only by its explicit KB commands below.

## Run

From the repository root in PowerShell:

```powershell
$env:SQLITE_SOURCE_PATH = "C:\path\to\gpv2-incidents.db"
$env:SUPABASE_POSTGRES_CONNECTION_STRING = "<set from a secure secret source>"
dotnet run --project .\src\IncidentIntelligence.DataMigration
```

The default run validates the source, confirms the five target tables and `InitialPostgres` migration are present, and reports whether the target is empty or matches the expected transferred data. It does not insert data.

To inspect provider-specific EF model mappings without opening either database connection:

```powershell
dotnet run --project .\src\IncidentIntelligence.DataMigration -- --check-model
```

Only after reviewing a successful validation and explicitly authorizing transfer should `--transfer` be used:

```powershell
dotnet run --project .\src\IncidentIntelligence.DataMigration -- --transfer
```

Transfer requires all five target application tables to be empty, runs inserts in a PostgreSQL transaction, retains source IDs, resets identity sequences from each table's maximum ID, and validates counts, foreign keys, values, dates, and WorkNotes afterward. `Dataset.ImportedAt` is marked UTC without timezone conversion and truncated to PostgreSQL microsecond precision. Incident timestamps remain strict: transfer stops if their precision cannot be represented exactly.

## Knowledge article import

The KB import reads `data/knowledge/kb_articles.json` by searching upward from the current and application directories. Run these commands from the repository root and keep `SUPABASE_POSTGRES_CONNECTION_STRING` in an environment/secret store.

To validate only the local JSON source without opening a database connection:

```powershell
dotnet run --project .\src\IncidentIntelligence.DataMigration -- --check-kbs-source
```

The read-only validation command is:

```powershell
dotnet run --project .\src\IncidentIntelligence.DataMigration -- --validate-kbs
```

It validates all 85 source records and unique `(number, version)` pairs, confirms the `AddKnowledgeArticles` migration is recorded in PostgreSQL, and requires `public.KnowledgeArticles` to be empty. It does not insert data.

Import requires the explicit `--import-kbs` option:

```powershell
dotnet run --project .\src\IncidentIntelligence.DataMigration -- --import-kbs
```

The import rechecks the migration and empty-table preconditions inside a serializable PostgreSQL transaction, inserts every article without workflow filtering or date/time conversion, and verifies all eight source fields and zero-based JSON array `SourceOrder` values before commit. Existing incident, dataset, and support knowledge tables are not written by this command.
