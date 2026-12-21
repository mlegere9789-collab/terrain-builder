#!/usr/bin/env python3
"""Fetches an Azure access token for a service principal (the "app registration" you create in the Azure portal) and prints ONLY the token on standard output. Standard library only.

    AZURE_TENANT_ID=... AZURE_CLIENT_ID=... AZURE_CLIENT_SECRET=... AZURE_TOKEN_SCOPE=https://codesigning.azure.net/.default python3 -I azure_token.py

The three variables are the usual names of Azure's own tools. The scope is https://codesigning.azure.net/.default for Microsoft's Artifact Signing (formerly Trusted Signing) and
https://vault.azure.net/.default for Azure Key Vault. The secret is read from the environment and sent over HTTPS to login.microsoftonline.com (or AZURE_AUTHORITY_HOST: only
https://, or http://127.0.0.1 for a test); it is never printed and never put on a command line. jsign then takes the token as its key store password (`--storepass env:TERRA_SIGN_STOREPASS`).
This is the OAuth 2.0 "client credentials" request described on learn.microsoft.com ("Microsoft identity platform and the OAuth 2.0 client credentials flow"). Exit 0: token printed; 1: refused or failed.
"""
import json
import os
import re
import sys
import urllib.error
import urllib.parse
import urllib.request


def main():
    tenant = os.environ.get("AZURE_TENANT_ID", "")
    client = os.environ.get("AZURE_CLIENT_ID", "")
    secret = os.environ.get("AZURE_CLIENT_SECRET", "")
    scope = os.environ.get("AZURE_TOKEN_SCOPE", "https://codesigning.azure.net/.default")
    host = os.environ.get("AZURE_AUTHORITY_HOST", "https://login.microsoftonline.com").rstrip("/")
    missing = [n for n, v in (("AZURE_TENANT_ID", tenant), ("AZURE_CLIENT_ID", client), ("AZURE_CLIENT_SECRET", secret)) if not v]
    if missing:
        print("azure_token: these variables are empty: " + ", ".join(missing), file=sys.stderr)
        return 1
    if not re.match(r"^[A-Za-z0-9.-]{1,255}$", tenant):
        print("azure_token: AZURE_TENANT_ID is not a tenant id (a GUID) or a domain name", file=sys.stderr)
        return 1
    if not (host.startswith("https://") or host.startswith("http://127.0.0.1")):
        print("azure_token: AZURE_AUTHORITY_HOST must be https://... (or http://127.0.0.1... for a test)", file=sys.stderr)
        return 1
    body = urllib.parse.urlencode({"grant_type": "client_credentials", "client_id": client, "client_secret": secret, "scope": scope}).encode("ascii")
    req = urllib.request.Request(host + "/" + tenant + "/oauth2/v2.0/token", data=body, headers={"Content-Type": "application/x-www-form-urlencoded"}, method="POST")
    try:
        with urllib.request.urlopen(req, timeout=30) as r:
            data = json.loads(r.read().decode("utf-8"))
    except urllib.error.HTTPError as ex:
        try:
            err = json.loads(ex.read().decode("utf-8"))
            why = str(err.get("error_description") or err.get("error") or ex.code).splitlines()[0][:300]
        except Exception:
            why = "HTTP " + str(ex.code)
        print("azure_token: Azure refused the sign-in: " + why, file=sys.stderr)
        return 1
    except (urllib.error.URLError, OSError, ValueError) as ex:
        print("azure_token: no answer from the sign-in service (" + str(getattr(ex, "reason", ex))[:200] + ")", file=sys.stderr)
        return 1
    token = data.get("access_token")
    if not token:
        print("azure_token: the answer holds no access_token", file=sys.stderr)
        return 1
    sys.stdout.write(token)
    return 0


if __name__ == "__main__":
    sys.exit(main())
