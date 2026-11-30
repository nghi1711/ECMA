"""NFR-05: 10 sessions, 100 requests after warmup; run against performance-fixture.sql data."""
import concurrent.futures
import json
import os
import time
import urllib.request

base = os.environ.get("ECMA_HTTP_URL", "http://127.0.0.1:5030")

def measure(_):
    opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor())
    elapsed = []
    for i in range(10):
        start = time.perf_counter()
        with opener.open(base + "/", timeout=10) as response:
            assert response.status == 200
            response.read()
        elapsed.append(time.perf_counter() - start)
    return elapsed

with urllib.request.urlopen(base + "/", timeout=30) as warmup:
    assert warmup.status == 200
with concurrent.futures.ThreadPoolExecutor(max_workers=10) as pool:
    samples = sorted(value for group in pool.map(measure, range(10)) for value in group)
result = {"requests": len(samples), "concurrent_sessions": 10, "p95_seconds": round(samples[94], 4), "max_seconds": round(max(samples), 4), "within_3_seconds": sum(t <= 3 for t in samples)}
print(json.dumps(result))
assert sum(t <= 3 for t in samples) >= 95, result
