# SPDX-License-Identifier: CC0-1.0
"""Serve an explicitly supplied local Unity Web build to loopback."""
import argparse
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import urlsplit


class UnityWebHandler(SimpleHTTPRequestHandler):
    def end_headers(self):
        encoding = self.content_encoding(self.path)
        if encoding:
            self.send_header("Content-Encoding", encoding)
        super().end_headers()

    def guess_type(self, path):
        suffix = Path(path).suffix
        if suffix in (".br", ".gz"):
            path = path.removesuffix(suffix)
        if path.endswith(".wasm"):
            return "application/wasm"
        if path.endswith(".data"):
            return "application/octet-stream"
        return super().guess_type(path)

    @staticmethod
    def content_encoding(path):
        suffix = Path(urlsplit(path).path).suffix
        return {".br": "br", ".gz": "gzip"}.get(suffix)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("directory", type=Path)
    args = parser.parse_args()
    directory = args.directory.resolve(strict=True)
    if not (directory / "index.html").is_file() or not (directory / "Build").is_dir():
        parser.error("Select an existing Unity Web player output.")
    serve = partial(UnityWebHandler, directory=directory)
    with ThreadingHTTPServer(("127.0.0.1", 0), serve) as server:
        print(f"http://127.0.0.1:{server.server_port}/", flush=True)
        server.serve_forever()


if __name__ == "__main__":
    main()
