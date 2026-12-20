"""Check an Evaluation run and a duplicate delivery against local Compose."""

import argparse
import base64
import json
import os
from pathlib import Path
import subprocess
import sys
import time
from urllib.error import HTTPError, URLError
from urllib.request import Request, urlopen


ROOT = Path(__file__).resolve().parents[1]
QUESTIONS = "data/questions.json"
QUEUE = "evaluation.cases.v1"


def request_json(url, *, body=None, headers=None, timeout=5):
    request = Request(url, headers=headers or {})
    if body is not None:
        request.data = json.dumps(body).encode("utf-8")
        request.add_header("Content-Type", "application/json")
    try:
        with urlopen(request, timeout=timeout) as response:
            return response.status, response.headers, json.load(response)
    except HTTPError as error:
        detail = error.read().decode("utf-8", errors="replace")
        raise RuntimeError(f"{request.get_method()} {url} returned {error.code}: {detail}") from error


def import_versions():
    dataset_store = os.getenv("RAG_DATASET_STORE", ".artifacts/dataset-store")
    command = [
        "dotnet", "run", "--project", "src/RagAudit.Datasets", "--configuration", "Release",
        "--", "import", dataset_store, "data/corpus", QUESTIONS, "data/experiments/chunks-400.json",
    ]
    result = subprocess.run(
        command, cwd=ROOT, capture_output=True, encoding="utf-8", errors="replace", timeout=120,
    )
    if result.returncode:
        raise RuntimeError(f"Dataset import failed:\n{result.stdout}{result.stderr}")
    return json.loads(result.stdout)


def wait_for_run(url):
    deadline = time.monotonic() + 120
    while time.monotonic() < deadline:
        _, _, run = request_json(url)
        if run["status"] != "Running":
            return run
        time.sleep(0.25)
    raise RuntimeError(f"Run did not finish in time: {url}")


def verify_duplicate(management_url, headers, run_id, results_url, results):
    queue_url = f"{management_url}/api/queues/%2F/{QUEUE}"
    _, _, queue = request_json(queue_url, headers=headers)
    acked_before = queue.get("message_stats", {}).get("ack", 0)
    payload = {"RunId": run_id, "CaseId": results[0]["caseId"], "Attempt": 1}
    _, _, publication = request_json(
        f"{management_url}/api/exchanges/%2F/amq.default/publish",
        headers=headers,
        body={
            "properties": {},
            "routing_key": QUEUE,
            "payload": json.dumps(payload),
            "payload_encoding": "string",
        },
    )
    if not publication["routed"]:
        raise RuntimeError("RabbitMQ could not route the duplicate delivery.")

    deadline = time.monotonic() + 20
    while time.monotonic() < deadline:
        _, _, queue = request_json(queue_url, headers=headers)
        if queue.get("message_stats", {}).get("ack", 0) > acked_before:
            break
        time.sleep(0.5)
    else:
        raise RuntimeError("RabbitMQ did not acknowledge the duplicate delivery.")

    _, _, after = request_json(results_url)
    if results != after:
        raise RuntimeError("The duplicate delivery changed the saved results.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--api", default="http://localhost:5101")
    parser.add_argument("--rabbit-management", default="http://localhost:15672")
    args = parser.parse_args()

    versions = import_versions()
    request = {
        "corpusVersion": versions["corpus_version"],
        "questionSetVersion": versions["question_set_version"],
        "experimentVersion": versions["experiment_version"],
    }
    api = args.api.rstrip("/")
    status, headers, run = request_json(f"{api}/api/runs", body=request, timeout=120)
    run_path = f"/api/runs/{run['runId']}"
    if status != 201 or headers.get("Location") != run_path:
        raise RuntimeError("Evaluation API did not return 201 with the run location.")

    run_url = f"{api}{run_path}"
    questions = json.loads((ROOT / QUESTIONS).read_text(encoding="utf-8-sig"))["cases"]
    expected_ids = {question["case_id"] for question in questions}
    state = wait_for_run(run_url)
    if state["status"] != "Completed" or state["succeeded"] != len(questions) or state["failed"] != 0:
        raise RuntimeError(f"Run {run['runId']} did not complete successfully: {state}")

    results_url = f"{run_url}/results"
    _, _, results = request_json(results_url)
    actual_ids = {result["caseId"] for result in results}
    if len(results) != len(questions) or actual_ids != expected_ids or any(
        result["state"] != "Succeeded" or not result["result"] for result in results
    ):
        raise RuntimeError("Evaluation API returned incomplete results.")

    _, _, metrics = request_json(f"{run_url}/metrics")
    answerable = sum(question["has_answer"] for question in questions)
    for name in ("hitAt5", "sourceInContext"):
        if metrics[name]["sampleSize"] != answerable:
            raise RuntimeError(f"Unexpected sample size for {name}: {metrics[name]}")
    for name in ("searchLatency", "generationLatency"):
        if metrics[name]["sampleSize"] != len(questions) or metrics[name]["p95Ms"] is None:
            raise RuntimeError(f"Missing latency metrics for {name}: {metrics[name]}")
    if metrics["technicalFailures"] != {"count": 0, "sampleSize": len(questions)}:
        raise RuntimeError(f"Unexpected technical failures: {metrics['technicalFailures']}")
    if any(result["assessment"]["answer"] is None or result["diagnosis"] is None for result in results):
        raise RuntimeError("The deterministic judge did not produce a saved assessment and diagnosis per case.")

    password = os.getenv("RABBITMQ_DEFAULT_PASS", "rag-audit-local")
    credentials = base64.b64encode(f"rag_audit:{password}".encode("utf-8")).decode("ascii")
    verify_duplicate(
        args.rabbit_management.rstrip("/"), {"Authorization": f"Basic {credentials}"},
        run["runId"], results_url, results,
    )
    print(f"Run {run['runId']} completed with {len(results)} results. Duplicate delivery acknowledged.")


if __name__ == "__main__":
    try:
        main()
    except (RuntimeError, URLError, TimeoutError, subprocess.TimeoutExpired) as error:
        sys.exit(str(error))
