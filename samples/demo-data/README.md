# Demo data

`demo-traces.json` is a ready-made ingestion batch (`POST /api/v1/ingest`): 8 traces and 21 observations with nested steps
(pipelines, retrieval, tool calls), a rate-limit failure, a tool timeout inside an otherwise successful run, a local model
(Ollama) and plain chat calls. Times are on 22 December 2026, so use a wide date range in the dashboard.

Send it with one command (see `CLAUDE.md` for how to get an API key):

```bash
curl -sS -X POST http://localhost:5080/api/v1/ingest -H "x-api-key: $LLMOBS_API_KEY" -H "Content-Type: application/json" --data-binary @samples/demo-data/demo-traces.json
```

The ids are fixed, so sending it again does not create duplicates. `DemoDataTests` in the server tests keep the file valid
when the ingestion contract changes. Costs are not in the file: the server calculates them from its price list.
