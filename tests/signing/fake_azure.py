#!/usr/bin/env python3
"""A throwaway stand-in for the two Azure services that the Artifact Signing route talks to, for testing the plumbing offline. NOT Azure: it only speaks the requests that jsign 7.x
(`--storetype TRUSTEDSIGNING`) and scripts/signing/azure_token.py make, as read from jsign's own classes and documentation, and signs with the throwaway key you give it.

    python3 -I fake_azure.py <port> <key.pem> <cert.der> <log-file>      then http://127.0.0.1:<port> is both the token endpoint and the signing endpoint

  POST /<tenant>/oauth2/v2.0/token                                                    -> {"access_token": "fake-token-<tenant>", ...}  (checks the form fields)
  POST /codesigningaccounts/<account>/certificateprofiles/<profile>/sign?api-version=...   (Authorization: Bearer fake-token-...)  -> {"operationId": ...}
  GET  /codesigningaccounts/<account>/certificateprofiles/<profile>/sign/<operationId>?api-version=...  -> {"status": "Succeeded", "signature": ..., "signingCertificate": ...}

Every request is appended to the log file (method, path, whether the bearer token was right, the account and profile); secrets are never written. Real Azure may differ from this in details
that jsign does not use; that is why a run against it is still the owner's test (docs/SIGNING_SETUP.md). Needs the `openssl` command. Standard library only.
"""
import base64
import http.server
import json
import re
import subprocess
import sys
import tempfile
import urllib.parse

port, key, cert_der, logfile = int(sys.argv[1]), sys.argv[2], sys.argv[3], sys.argv[4]
CERT_B64 = base64.b64encode(base64.b64encode(open(cert_der, "rb").read())).decode("ascii")   # jsign decodes the field twice: the service sends base64 text of the base64 certificate data
OPS = {}


def log(line):
    with open(logfile, "a") as f:
        f.write(line + "\n")


def rsa_sign_digest(digest, alg):
    h = {"RS256": "sha256", "RS384": "sha384", "RS512": "sha512"}[alg]
    with tempfile.NamedTemporaryFile(delete=False) as t:
        t.write(digest)
        name = t.name
    out = subprocess.run(["openssl", "pkeyutl", "-sign", "-inkey", key, "-in", name, "-pkeyopt", "digest:" + h], check=True, capture_output=True).stdout
    return out


class H(http.server.BaseHTTPRequestHandler):
    def _send(self, code, obj):
        b = json.dumps(obj).encode("utf-8")
        self.send_response(code)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(b)))
        self.end_headers()
        self.wfile.write(b)

    def _body(self):
        n = int(self.headers.get("Content-Length") or 0)
        return self.rfile.read(n) if n else b""

    def do_POST(self):
        body = self._body()
        m = re.match(r"^/([^/]+)/oauth2/v2\.0/token$", self.path)
        if m:
            form = urllib.parse.parse_qs(body.decode("ascii"))
            ok = form.get("grant_type") == ["client_credentials"] and form.get("client_id") and form.get("client_secret") and form.get("scope")
            log("POST token tenant=%s scope=%s form_ok=%s" % (m.group(1), (form.get("scope") or ["?"])[0], bool(ok)))
            if not ok:
                return self._send(400, {"error": "invalid_request", "error_description": "fake: form fields missing"})
            if form["client_secret"][0] == "wrong-secret":
                return self._send(401, {"error": "invalid_client", "error_description": "fake: the client secret is wrong"})
            return self._send(200, {"token_type": "Bearer", "expires_in": 3599, "access_token": "fake-token-" + m.group(1)})
        m = re.match(r"^/codesigningaccounts/([^/]+)/certificateprofiles/([^/]+)/sign\?api-version=", self.path)
        if m:
            bearer = (self.headers.get("Authorization") or "")
            good = bearer.startswith("Bearer fake-token-")
            log("POST sign account=%s profile=%s bearer_ok=%s" % (m.group(1), m.group(2), good))
            if not good:
                return self._send(401, {"errorDetail": {"code": "Unauthorized", "message": "fake: bad token"}})
            req = json.loads(body.decode("utf-8"))
            op = "op%d" % (len(OPS) + 1)
            OPS[op] = rsa_sign_digest(base64.b64decode(req["digest"]), req["signatureAlgorithm"])
            return self._send(200, {"operationId": op, "status": "InProgress"})
        log("POST unknown " + self.path)
        self._send(404, {})

    def do_GET(self):
        m = re.match(r"^/codesigningaccounts/([^/]+)/certificateprofiles/([^/]+)/sign/([^/?]+)\?api-version=", self.path)
        if m and m.group(3) in OPS:
            log("GET operation account=%s profile=%s bearer_ok=%s" % (m.group(1), m.group(2), (self.headers.get("Authorization") or "").startswith("Bearer fake-token-")))
            return self._send(200, {"status": "Succeeded", "signature": base64.b64encode(OPS[m.group(3)]).decode("ascii"), "signingCertificate": CERT_B64})
        log("GET unknown " + self.path)
        self._send(404, {})

    def log_message(self, *a):
        pass


http.server.HTTPServer(("127.0.0.1", port), H).serve_forever()
