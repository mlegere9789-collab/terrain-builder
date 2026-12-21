#!/usr/bin/env python3
"""A throwaway RFC 3161 timestamp server for testing the signing plumbing offline. NOT a trusted time source: it answers with a throwaway certificate.

    python3 -I local_tsa.py <folder> <port>      makes <folder>/tsa.key, tsa.crt and tsa.cnf (needs the `openssl` command), then serves http://127.0.0.1:<port>/

jsign (and signtool) send a timestamp request to such a server and attach the answer to the signature; this lets `scripts/test-signing.sh` check that the
timestamp is really attached, without the internet. Standard library only.
"""
import http.server, os, subprocess, sys, tempfile

folder, port = sys.argv[1], int(sys.argv[2])
os.makedirs(folder, exist_ok=True)
key, crt, cnf = (os.path.join(folder, n) for n in ("tsa.key", "tsa.crt", "tsa.cnf"))
if not os.path.exists(crt):
    ext = os.path.join(folder, "tsa-cert.cnf")
    with open(ext, "w") as f:
        f.write("[req]\ndistinguished_name=dn\nx509_extensions=v3\nprompt=no\n[dn]\nCN=Throwaway test timestamp server (not a time source)\n"
                "[v3]\nbasicConstraints=CA:FALSE\nkeyUsage=critical,digitalSignature\nextendedKeyUsage=critical,timeStamping\n")
    subprocess.run(["openssl", "req", "-x509", "-newkey", "rsa:2048", "-nodes", "-keyout", key, "-out", crt, "-days", "2", "-config", ext], check=True, capture_output=True)
with open(cnf, "w") as f:
    f.write("""[tsa]
default_tsa = tsa_config
[tsa_config]
dir = %s
serial = %s/tsa.serial
crypto_device = builtin
signer_cert = %s
certs = %s
signer_key = %s
signer_digest = sha256
default_policy = 1.2.3.4.1
other_policies = 1.2.3.4.1
digests = sha1, sha256, sha384, sha512
accuracy = secs:1
ordering = yes
tsa_name = yes
ess_cert_id_chain = no
ess_cert_id_alg = sha256
""" % (folder, folder, crt, crt, key))
serial = os.path.join(folder, "tsa.serial")
if not os.path.exists(serial):
    with open(serial, "w") as f:
        f.write("01\n")


class H(http.server.BaseHTTPRequestHandler):
    def do_POST(self):
        n = int(self.headers.get("Content-Length", "0"))
        req = self.rfile.read(n)
        with tempfile.TemporaryDirectory() as t:
            q, r = os.path.join(t, "q.tsq"), os.path.join(t, "r.tsr")
            with open(q, "wb") as f:
                f.write(req)
            p = subprocess.run(["openssl", "ts", "-reply", "-queryfile", q, "-config", cnf, "-out", r], capture_output=True)
            if p.returncode != 0:
                self.send_response(500)
                self.end_headers()
                sys.stderr.write(p.stderr.decode("utf-8", "replace"))
                return
            with open(r, "rb") as f:
                body = f.read()
        self.send_response(200)
        self.send_header("Content-Type", "application/timestamp-reply")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def log_message(self, *a):
        pass


http.server.HTTPServer(("127.0.0.1", port), H).serve_forever()
