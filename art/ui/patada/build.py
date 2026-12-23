"""Render the "Patada" UI textures (logo, cat heads, paw, glyphs) into com.camitan.content/Textures/UI.

Standard library only. Uses a headless Chrome or Edge to run index.html; set CHROME_PATH to override the lookup.
"""
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
import os
import shutil
import subprocess
import sys
import tempfile
import threading

ART = Path(__file__).resolve().parents[1]
OUTPUT = ART.parents[1] / "Packages/com.camitan.content/Textures/UI"
BROWSERS = [os.environ.get("CHROME_PATH", ""), "C:/Program Files/Google/Chrome/Application/chrome.exe",
            "C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe", "/usr/bin/google-chrome", "/usr/bin/chromium"]
finished = threading.Event()
errors = []


class Handler(SimpleHTTPRequestHandler):
    def __init__(self, *args, **kwargs):
        super().__init__(*args, directory=str(ART), **kwargs)

    def do_POST(self):
        body = self.rfile.read(int(self.headers["Content-Length"] or 0))
        if self.path.startswith("/out/"):
            name = Path(self.path).name
            (OUTPUT / name).write_bytes(body)
            print("Rendered", name)
        else:
            if self.path == "/fail":
                errors.append(body.decode())
            finished.set()
        self.send_response(204)
        self.end_headers()

    def log_message(self, *_):
        pass


browser = next((path for path in BROWSERS if path and Path(path).exists()), None)
if browser is None:
    sys.exit("No Chrome or Edge found; set CHROME_PATH.")
server = ThreadingHTTPServer(("127.0.0.1", 0), Handler)
threading.Thread(target=server.serve_forever, daemon=True).start()
profile = tempfile.mkdtemp()
process = subprocess.Popen([browser, "--headless=new", "--disable-gpu", "--no-first-run", f"--user-data-dir={profile}",
                            f"http://127.0.0.1:{server.server_port}/patada/index.html"],
                           stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
done = finished.wait(45)
process.terminate()
process.wait(10)
shutil.rmtree(profile, ignore_errors=True)
server.shutdown()
if errors or not done:
    sys.exit("Rendering failed: " + (errors[0] if errors else "timed out"))
