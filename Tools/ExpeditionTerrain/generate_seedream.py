"""Generate the approved terrain set through the user's Seedream endpoint.
Credentials are read from ARK_API_KEY or a hidden terminal prompt, never saved.
Original API images and a credential-free provenance receipt are retained.
"""
import argparse
import base64
import concurrent.futures
import getpass
import hashlib
import io
import ipaddress
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import time
import urllib.parse
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
ENDPOINT = "https://ark.cn-beijing.volces.com/api/v3/images/generations"
MODEL = "doubao-seedream-5-5-261028"
OUTPUT = ROOT / "output/imagegen/seedream-terrain-v2"
PENDING = OUTPUT / "pending-downloads"
PROMPTS = ROOT / "Art/Generated/ExpeditionTerrain/Seedream-v2/prompts.jsonl"
API_ADDRESS = None
IMAGE_ADDRESS = None
def post_json(payload, key):
    # macOS curl uses the system TLS trust store. Credentials are supplied through
    # stdin configuration, never command arguments, files or a subprocess shell.
    with tempfile.TemporaryDirectory(prefix="seedream-request-") as directory:
        path = Path(directory) / "request.json"
        path.write_text(json.dumps(payload))
        config = "header = " + json.dumps("Authorization: Bearer " + key) + "\n"
        config += 'header = "Content-Type: application/json"\n'
        command = ["/usr/bin/curl", "--config", "-", "--silent", "--show-error", "--ipv4",
             "--connect-timeout", "20", "--max-time", "240",
             "--request", "POST", "--url", ENDPOINT,
             "--data-binary", "@" + str(path), "--write-out", "\n%{http_code}"]
        if API_ADDRESS:
            command += ["--resolve", "ark.cn-beijing.volces.com:443:" + API_ADDRESS]
        for attempt in range(3):
            result = subprocess.run(command, input=config.encode(), capture_output=True, timeout=255)
            detail = result.stderr.decode("utf-8", "replace")
            # Retry only a failure before an HTTP request can reach the model.
            not_connected = result.returncode in (6,7) or (result.returncode == 28 and "Failed to connect" in detail)
            if not not_connected or attempt == 2:
                break
            print("Connection unavailable; retrying before request submission.", flush=True)
            time.sleep(2)
    if result.returncode:
        raise RuntimeError("Transport failure: " + result.stderr.decode("utf-8", "replace").replace(key, "[REDACTED]"))
    body, status = result.stdout.rsplit(b"\n", 1)
    response = json.loads(body)
    if int(status) >= 400:
        error = response.get("error", {})
        raise RuntimeError("HTTP " + status.decode() + " " + str(error.get("code")) + ": " + str(error.get("message")).replace(key, "[REDACTED]"))
    return response


def generate(job, key, download_image=True):
    stem = job["asset"]
    if not stem or any(c not in "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_-" for c in stem):
        raise ValueError("Invalid asset ID")
    image_path = OUTPUT / (stem + ".jpg")
    receipt_path = OUTPUT / (stem + ".json")
    pending_path = PENDING / (stem + ".json")
    if image_path.exists() and receipt_path.exists():
        receipt = json.loads(receipt_path.read_text())
        if hashlib.sha256(image_path.read_bytes()).hexdigest() == receipt.get("sha256"):
            print(stem + ": already complete", flush=True)
            return
        raise RuntimeError(stem + ": existing image hash mismatch")
    payload = {
        "model": MODEL, "prompt": job["prompt"], "size": "2K",
        "response_format": "url", "output_format": "jpeg", "watermark": False,
    }
    started = time.monotonic()
    if pending_path.is_file():
        print(stem + ": resuming saved image download (no generation request)", flush=True)
        result = json.loads(pending_path.read_text())
    else:
        print(stem + ": requesting", flush=True)
        result = post_json(payload, key)
        PENDING.mkdir(parents=True, exist_ok=True)
        pending_path.write_text(json.dumps(result))
        pending_path.chmod(0o600)
    if not download_image:
        print(stem + ": generation result saved; download pending", flush=True)
        return
    data = result.get("data", [])
    if not data or data[0].get("error"):
        raise RuntimeError(stem + ": provider returned no image")
    item = data[0]
    if "url" in item:
        url = item["url"]
        parsed = urllib.parse.urlparse(url)
        if parsed.scheme != "https" or not parsed.hostname:
            raise RuntimeError(stem + ": image download URL must use HTTPS")
        # Download requests never carry the API Authorization header.
        download_path = PENDING / (stem + ".jpg.part")
        command = ["/usr/bin/curl", "--fail", "--silent", "--show-error", "--ipv4",
             "--location", "--proto", "=https", "--proto-redir", "=https",
             "--continue-at", "-",
             "--connect-timeout", "15", "--max-time", "90", "--url", url,
             "--output", str(download_path)]
        if IMAGE_ADDRESS and parsed.hostname == "ark-acg-cn-beijing.tos-cn-beijing.volces.com":
            command += ["--resolve", parsed.hostname + ":443:" + IMAGE_ADDRESS]
        complete_part = False
        if download_path.is_file():
            try:
                with Image.open(download_path) as saved:
                    saved.verify()
                complete_part = True
            except (OSError, ValueError):
                pass
        for attempt in range(3):
            download = subprocess.CompletedProcess(command, 0, b"", b"") if complete_part else subprocess.run(command, capture_output=True, timeout=100)
            if not download.returncode:
                break
            count = download_path.stat().st_size if download_path.exists() else 0
            print(stem + ": downloaded " + str(count) + " bytes; resuming saved image", flush=True)
            time.sleep(2)
        if download.returncode:
            detail = download.stderr.decode("utf-8", "replace").replace(url, parsed.hostname)
            raise RuntimeError(stem + ": image download failed; saved response retained. " + detail)
        image_bytes = download_path.read_bytes()
        if len(image_bytes) > 64 * 1024 * 1024:
            raise RuntimeError(stem + ": unexpected image size")
    elif "b64_json" in item:
        image_bytes = base64.b64decode(item["b64_json"], validate=True)
    else:
        raise RuntimeError(stem + ": image response lacks url or b64_json")
    with Image.open(io.BytesIO(image_bytes)) as im:
        im.load()
        size = list(im.size)
        fmt = im.format
        if min(size) < 1024 or (stem.startswith("Ground_") and size[0] != size[1]):
            raise RuntimeError(stem + ": unexpected master dimensions " + str(size))
    if fmt != "JPEG":
        raise RuntimeError(stem + ": provider did not honor JPEG output; original is " + str(fmt))
    image_path.write_bytes(image_bytes)
    receipt = {
        "provider": "Volcengine Ark", "endpoint": ENDPOINT, "model_requested": MODEL,
        "model_returned": result.get("model"),
        "request": payload, "width": size[0], "height": size[1], "format": fmt,
        "sha256": hashlib.sha256(image_bytes).hexdigest(),
        "elapsed_seconds": round(time.monotonic() - started, 2),
        "usage": result.get("usage"), "created": result.get("created"),
    }
    receipt_path.write_text(json.dumps(receipt, ensure_ascii=False, indent=2) + "\n")
    pending_path.unlink(missing_ok=True)
    (PENDING / (stem + ".jpg.part")).unlink(missing_ok=True)
    print(stem + ": saved " + str(size) + " in " + str(receipt["elapsed_seconds"]) + "s", flush=True)


def main():
    global API_ADDRESS, IMAGE_ADDRESS, OUTPUT, PENDING, PROMPTS
    parser = argparse.ArgumentParser()
    parser.add_argument("--only", help="Comma-separated exact asset IDs, or legacy biome names")
    parser.add_argument("--input", type=Path, help="JSONL prompt manifest; keeps terrain defaults when omitted")
    parser.add_argument("--out-dir", type=Path, help="Master/receipt directory")
    parser.add_argument("--workers", type=int, default=2)
    parser.add_argument("--generate-only", action="store_true", help="Save generation responses for later retrieval")
    parser.add_argument("--api-ip", help="Optional verified endpoint IPv4 for this run; HTTPS hostname verification remains enabled")
    parser.add_argument("--image-ip", help="Optional verified official image host IPv4 for this run")
    args = parser.parse_args()
    if args.input:
        PROMPTS = args.input.resolve()
    if args.out_dir:
        OUTPUT = args.out_dir.resolve()
    PENDING = OUTPUT / "pending-downloads"
    API_ADDRESS = str(ipaddress.IPv4Address(args.api_ip)) if args.api_ip else None
    IMAGE_ADDRESS = str(ipaddress.IPv4Address(args.image_ip)) if args.image_ip else None
    jobs = [json.loads(line) for line in PROMPTS.read_text().splitlines() if line.strip()]
    if args.only:
        available = {job["asset"] for job in jobs}
        selected = {name.strip() if name.strip() in available else "Ground_" + name.strip() + "_v2" for name in args.only.split(",")}
        jobs = [job for job in jobs if job["asset"] in selected]
        if len(jobs) != len(selected):
            parser.error("unknown asset or biome")
    needs_key = any(not (PENDING / (job["asset"] + ".json")).exists()
                    and not (OUTPUT / (job["asset"] + ".jpg")).exists() for job in jobs)
    key = (os.environ.get("ARK_API_KEY") or getpass.getpass("Seedream API key (hidden): ")) if needs_key else ""
    if needs_key and not key:
        raise SystemExit("Missing API key")
    OUTPUT.mkdir(parents=True, exist_ok=True)
    (OUTPUT / ".gitignore").write_text("pending-downloads/\n")
    with concurrent.futures.ThreadPoolExecutor(max_workers=max(1, min(2, args.workers))) as executor:
        futures = [executor.submit(generate, job, key, not args.generate_only) for job in jobs]
        failed = 0
        for future in concurrent.futures.as_completed(futures):
            try:
                future.result()
            except Exception as error:
                failed += 1
                print(str(error).replace(key, "[REDACTED]") if key else str(error), file=sys.stderr, flush=True)
    raise SystemExit(1 if failed else 0)


if __name__ == "__main__":
    main()
