#!/usr/bin/env python3
"""Checks that a PE file (.dll, .exe, .rhp, .gha) carries an Authenticode signature block that belongs to THIS content. Standard library only.

    python3 -I verify_authenticode.py [--require-timestamp] <file> [<file> ...]

What it checks, per file:
  1. the file is a PE file with a certificate table (the signature block);
  2. the block is a PKCS#7 SignedData whose content is the Authenticode "SpcIndirectDataContent";
  3. the digest inside that content equals the Authenticode digest of the file computed here from the bytes (so the file was not changed after it was signed);
  4. with --require-timestamp: the signature carries an RFC 3161 (or Authenticode) timestamp.
  5. when the signer's key is RSA: the message digest in the signed attributes equals the hash of the signed content, and the signature over those attributes verifies with the public key
     of the signer's certificate (the maths is done here with Python's integers; a file whose block was edited, or signed with another key than the certificate's, fails);
  6. the certificates that came with the signature are listed (the signer, then each issuer found in the block), each one is checked to be signed by the next, and the signer's validity
     dates are compared with today (an expired certificate without a timestamp fails: the signature would stop being accepted).
What it does NOT check, and says so in its output: whether the chain ends at a root that Windows trusts, revocation, the time of the timestamp, the certificate's purpose (code signing), or whether any
App Control / Smart App Control policy trusts the publisher. Those are the job of `signtool verify /pa` (Windows runs it in the GitHub workflow's Windows job) and of the policy itself.
A self-signed test certificate passes everything above and is trusted by nobody. When the details of the block cannot be read (an unusual encoding, a key that is not RSA) the output says
"details not read" and the file is judged by checks 1 to 4 only.

Exit code 0: every file passed; 1: a file failed (a plain sentence says why); 2: wrong usage.
"""
import hashlib, struct, sys

OID = {
    bytes.fromhex("2A864886F70D010702"): "signedData",
    bytes.fromhex("2B060104018237020104"): "spcIndirectDataContent",
    bytes.fromhex("608648016503040201"): "sha256",
    bytes.fromhex("2B0E03021A"): "sha1",
    bytes.fromhex("608648016503040202"): "sha384",
    bytes.fromhex("608648016503040203"): "sha512",
}
ALGS = {"sha1": hashlib.sha1, "sha256": hashlib.sha256, "sha384": hashlib.sha384, "sha512": hashlib.sha512}
# timestamp markers (DER-encoded OIDs): RFC 3161 token attribute id-aa-timeStampToken, MS RFC3161 counter-signature, PKCS#9 counterSignature
TS_MARKERS = [bytes.fromhex("060B2A864886F70D010910020E"), bytes.fromhex("060A2B0601040182370303 01".replace(" ", "")), bytes.fromhex("06092A864886F70D010906")]


class Bad(Exception):
    pass


def der(buf, pos):
    """One DER element at pos: (tag, content_start, content_end)."""
    if pos + 2 > len(buf):
        raise Bad("the signature block is cut short")
    tag = buf[pos]
    n = buf[pos + 1]
    p = pos + 2
    if n & 0x80:
        k = n & 0x7F
        if k == 0 or k > 4 or p + k > len(buf):
            raise Bad("the signature block has a malformed length")
        n = int.from_bytes(buf[p:p + k], "big")
        p += k
    if p + n > len(buf):
        raise Bad("the signature block is cut short")
    return tag, p, p + n


def children(buf, start, end):
    pos = start
    while pos < end:
        tag, s, e = der(buf, pos)
        yield tag, s, e, pos
        pos = e


def authenticode_digest(data, alg):
    if data[:2] != b"MZ":
        raise Bad("not a PE file (no MZ header)")
    pe = struct.unpack_from("<I", data, 0x3C)[0]
    if data[pe:pe + 4] != b"PE\0\0":
        raise Bad("not a PE file (no PE signature)")
    nsect = struct.unpack_from("<H", data, pe + 6)[0]
    opt_size = struct.unpack_from("<H", data, pe + 20)[0]
    opt = pe + 24
    magic = struct.unpack_from("<H", data, opt)[0]
    if magic not in (0x10B, 0x20B):
        raise Bad("not a PE32 / PE32+ optional header")
    checksum_off = opt + 64
    dd = opt + (96 if magic == 0x10B else 112)
    nrva = struct.unpack_from("<I", data, dd - 4)[0]
    if nrva < 5:
        raise Bad("no certificate table directory")
    sec_off = dd + 4 * 8
    cert_pos, cert_len = struct.unpack_from("<II", data, sec_off)
    size_of_headers = struct.unpack_from("<I", data, opt + 60)[0]
    h = alg()
    h.update(data[:checksum_off])
    h.update(data[checksum_off + 4:sec_off])
    h.update(data[sec_off + 8:size_of_headers])
    sections = []
    sect_table = opt + opt_size
    for i in range(nsect):
        raw_size, raw_ptr = struct.unpack_from("<II", data, sect_table + i * 40 + 16)
        if raw_size:
            sections.append((raw_ptr, raw_size))
    pos = size_of_headers
    for raw_ptr, raw_size in sorted(sections):
        h.update(data[raw_ptr:raw_ptr + raw_size])
        pos = max(pos, raw_ptr + raw_size)
    end = cert_pos if cert_pos else len(data)
    if end > pos:
        h.update(data[pos:end])
    elif not cert_pos and len(data) > pos:
        h.update(data[pos:])
    return h.digest(), cert_pos, cert_len


# ---- certificate details (5 and 6). Everything here is "soft": a block that cannot be understood is reported as "details not read", never as a failure; only a definite mismatch fails.
OID_RSA = bytes.fromhex("2A864886F70D010101")
OID_MESSAGE_DIGEST = bytes.fromhex("2A864886F70D010904")
OID_CN = bytes.fromhex("550403")
OID_O = bytes.fromhex("55040A")
SIG_OIDS = {  # signature algorithm OID -> hash name (RSA PKCS#1 v1.5)
    bytes.fromhex("2A864886F70D010105"): "sha1", bytes.fromhex("2A864886F70D01010B"): "sha256",
    bytes.fromhex("2A864886F70D01010C"): "sha384", bytes.fromhex("2A864886F70D01010D"): "sha512",
    bytes.fromhex("2A864886F70D010101"): None,
}
DIGEST_INFO = {
    "sha1": bytes.fromhex("3021300906052b0e03021a05000414"), "sha256": bytes.fromhex("3031300d060960864801650304020105000420"),
    "sha384": bytes.fromhex("3041300d060960864801650304020205000430"), "sha512": bytes.fromhex("3051300d060960864801650304020305000440"),
}


def whole(buf, pos):
    tag, s, e = der(buf, pos)
    return tag, pos, s, e


def rsa_verify(n, e, signature, expected_hash, hashname):
    k = (n.bit_length() + 7) // 8
    m = pow(int.from_bytes(signature, "big"), e, n).to_bytes(k, "big")
    want = b"\x00\x01" + b"\xff" * (k - len(DIGEST_INFO[hashname]) - len(expected_hash) - 3) + b"\x00" + DIGEST_INFO[hashname] + expected_hash
    return m == want


def name_text(buf, start, end):
    """A readable form of a distinguished name: the CN and O values."""
    out = []
    for _t, rs, re_, _p in children(buf, start, end):
        for _t2, as_, ae, _p2 in children(buf, rs, re_):
            kids = list(children(buf, as_, ae))
            if len(kids) == 2 and buf[kids[0][1]:kids[0][2]] in (OID_CN, OID_O):
                label = "CN" if buf[kids[0][1]:kids[0][2]] == OID_CN else "O"
                out.append(label + "=" + buf[kids[1][1]:kids[1][2]].decode("utf-8", "replace"))
    return ", ".join(out) or "(no name)"


def parse_time(buf, tag, s, e):
    import calendar
    t = buf[s:e].decode("ascii")
    if tag == 0x17:
        yy = int(t[0:2])
        year = 1900 + yy if yy >= 50 else 2000 + yy
        rest = t[2:]
    else:
        year, rest = int(t[0:4]), t[4:]
    mo, d, h, mi = int(rest[0:2]), int(rest[2:4]), int(rest[4:6]), int(rest[6:8])
    sec = int(rest[8:10]) if rest[8:10].isdigit() else 0
    return calendar.timegm((year, mo, d, h, mi, sec, 0, 0, 0))


def parse_cert(blob, pos):
    """{subject, issuer_der, subject_der, serial, n, e, not_before, not_after, tbs, sig, hash} of the certificate at pos (RSA keys only for n/e)."""
    _, cs, ce = der(blob, pos)
    top = list(children(blob, cs, ce))
    tbs_tag, tbs_start, tbs_cs, tbs_ce = whole(blob, top[0][3])
    kids = list(children(blob, tbs_cs, tbs_ce))
    i = 0
    if kids[0][0] == 0xA0:
        i = 1
    serial = blob[kids[i][1]:kids[i][2]]
    issuer = kids[i + 2]
    validity = kids[i + 3]
    subject = kids[i + 4]
    spki = kids[i + 5]
    vt = list(children(blob, validity[1], validity[2]))
    info = {"serial": serial, "issuer_der": blob[issuer[3]:issuer[2]], "subject_der": blob[subject[3]:subject[2]],
            "subject": name_text(blob, subject[1], subject[2]), "issuer": name_text(blob, issuer[1], issuer[2]),
            "not_before": parse_time(blob, vt[0][0], vt[0][1], vt[0][2]), "not_after": parse_time(blob, vt[1][0], vt[1][1], vt[1][2]),
            "tbs": blob[tbs_start:tbs_ce], "n": None, "e": None, "hash": None}
    sig_alg = list(children(blob, top[1][1], top[1][2]))[0]
    info["hash"] = SIG_OIDS.get(blob[sig_alg[1]:sig_alg[2]], "unknown")
    info["sig"] = blob[top[2][1] + 1:top[2][2]]
    sp = list(children(blob, spki[1], spki[2]))
    if blob[list(children(blob, sp[0][1], sp[0][2]))[0][1]:list(children(blob, sp[0][1], sp[0][2]))[0][2]] == OID_RSA:
        key = der(blob, sp[1][1] + 1)  # BIT STRING: one unused-bits byte, then RSAPublicKey
        nn, ee = list(children(blob, key[1], key[2]))[:2]
        info["n"] = int.from_bytes(blob[nn[1]:nn[2]], "big")
        info["e"] = int.from_bytes(blob[ee[1]:ee[2]], "big")
    return info


def details(blob, parts, content_info, signer_infos, spc_content_bytes, require_timestamp, has_ts, now=None):
    """The checks 5 and 6. Returns (notes, problem): notes are plain sentences, problem is None or the sentence that makes the file fail."""
    import time
    notes = []
    certs_el = [p for p in parts if p[0] == 0xA0]
    certs = []
    if certs_el:
        for _t, cs_, ce_, cpos in children(blob, certs_el[0][1], certs_el[0][2]):
            try:
                certs.append(parse_cert(blob, cpos))
            except (Bad, IndexError, ValueError, struct.error):
                pass
    if not certs:
        return ["details not read: no certificate came with the signature (jsign leaves out a self-signed certificate, which is what a self-signed test signature looks like; the signature of a real certificate authority carries its certificate)"], None
    si = list(children(blob, signer_infos[1], signer_infos[2]))[0]
    sk = list(children(blob, si[1], si[2]))      # version, issuerAndSerial, digestAlg, [0] signedAttrs, sigAlg, signature
    ias = list(children(blob, sk[1][1], sk[1][2]))
    issuer_der, serial = blob[ias[0][3]:ias[0][2]], blob[ias[1][1]:ias[1][2]]
    signer = None
    for c in certs:
        if c["issuer_der"] == issuer_der and c["serial"] == serial:
            signer = c
    if signer is None:
        return ["details not read: the signer's certificate is not in the block"], None
    notes.append("signer: " + signer["subject"])
    # chain inside the block: each certificate against the next that has its issuer's name
    chain = [signer]
    cur = signer
    for _ in range(8):
        nxt = [c for c in certs if c["subject_der"] == cur["issuer_der"] and c is not cur]
        if cur["subject_der"] == cur["issuer_der"] or not nxt:
            break
        issuer = nxt[0]
        if cur["n"] is None and issuer["n"] is None:
            break
        if issuer["n"] is not None and cur["hash"] in DIGEST_INFO:
            digest = hashlib.new(cur["hash"], cur["tbs"]).digest()
            if not rsa_verify(issuer["n"], issuer["e"], cur["sig"], digest, cur["hash"]):
                return notes, "the certificate of %s is not signed by %s: the certificates in the signature do not belong together" % (cur["subject"], issuer["subject"])
        chain.append(issuer)
        cur = issuer
    last = chain[-1]
    notes.append("certificates in the block: %d; chain read: %s" % (len(certs), " -> ".join(c["subject"] for c in chain)))
    if last["subject_der"] == last["issuer_der"]:
        notes.append("the chain ends at a self-signed certificate: Windows trusts the signature only if that exact certificate is in its trusted store (a test certificate is not)")
    else:
        notes.append("the chain ends at %s, whose issuer (%s) is not in the block: Windows builds the rest from its own store, and trusts the signature only if that ends at a root it trusts (not checked here)" % (last["subject"], last["issuer"]))
    # signature maths over the signed attributes
    attrs = [k for k in sk if k[0] == 0xA0]
    if attrs and signer["n"] is not None:
        a = attrs[0]
        attr_der = bytes([0x31]) + blob[a[3] + 1:a[2]]
        dalg = list(children(blob, sk[2][1], sk[2][2]))[0]
        hname = OID.get(blob[dalg[1]:dalg[2]])
        sigel = [k for k in sk if k[0] == 0x04][-1]
        if hname in DIGEST_INFO:
            digest = hashlib.new(hname, attr_der).digest()
            if not rsa_verify(signer["n"], signer["e"], blob[sigel[1]:sigel[2]], digest, hname):
                return notes, "the signature does not verify with the public key of the signer's certificate (the signed attributes were changed, or another key signed)"
            md = None
            for _t, as_, ae, _p in children(blob, a[1], a[2]):
                kids = list(children(blob, as_, ae))
                if blob[kids[0][1]:kids[0][2]] == OID_MESSAGE_DIGEST:
                    inner = list(children(blob, kids[1][1], kids[1][2]))[0]
                    md = blob[inner[1]:inner[2]]
            if md is not None and md != hashlib.new(hname, spc_content_bytes).digest():
                return notes, "the message digest in the signed attributes does not match the signed content"
            notes.append("signature calculation verified with the signer's public key (%s, RSA)" % hname)
    else:
        notes.append("signature calculation not checked (the signer's key is not RSA, or no signed attributes)")
    now = time.time() if now is None else now
    if signer["not_after"] < now and not has_ts:
        return notes, "the signer's certificate expired (%s) and the signature has no timestamp, so it is no longer accepted" % time.strftime("%Y-%m-%d", time.gmtime(signer["not_after"]))
    if signer["not_before"] > now + 86400:
        return notes, "the signer's certificate is not valid yet (from %s)" % time.strftime("%Y-%m-%d", time.gmtime(signer["not_before"]))
    notes.append("signer's certificate valid %s to %s%s" % (time.strftime("%Y-%m-%d", time.gmtime(signer["not_before"])), time.strftime("%Y-%m-%d", time.gmtime(signer["not_after"])), " (today is inside; with a timestamp the signature stays valid after the end date)" if signer["not_before"] <= now <= signer["not_after"] else " (today is outside; the timestamp's time is not read here)"))
    return notes, None


def check(path, require_timestamp, now=None):
    with open(path, "rb") as f:
        data = f.read()
    # the digest algorithm is only known after the block is read: take the block first
    _, cert_pos, cert_len = authenticode_digest(data, hashlib.sha256)
    if not cert_pos or not cert_len:
        raise Bad("no signature block (the file is not signed)")
    if cert_pos + cert_len > len(data) or cert_len < 16:
        raise Bad("the certificate table points outside the file")
    length, revision, ctype = struct.unpack_from("<IHH", data, cert_pos)
    if ctype != 2:
        raise Bad("the certificate table does not hold PKCS#7 signed data")
    blob = data[cert_pos + 8:cert_pos + length]
    tag, s, e = der(blob, 0)
    if tag != 0x30:
        raise Bad("the signature is not a DER sequence")
    kids = list(children(blob, s, e))
    if OID.get(blob[kids[0][1]:kids[0][2]]) != "signedData":
        raise Bad("the signature is not PKCS#7 SignedData")
    sd = der(blob, kids[1][3])          # [0] EXPLICIT
    signed = list(children(blob, sd[1], sd[2]))[0]
    parts = list(children(blob, signed[1], signed[2]))   # version, digestAlgorithms, contentInfo, [certs], signerInfos
    content_info = [p for p in parts if p[0] == 0x30][0]
    ci = list(children(blob, content_info[1], content_info[2]))
    if OID.get(blob[ci[0][1]:ci[0][2]]) != "spcIndirectDataContent":
        raise Bad("the signed content is not the Authenticode SpcIndirectDataContent")
    spc = list(children(blob, ci[1][1], ci[1][2]))[0]        # [0] EXPLICIT -> SEQUENCE
    spc_kids = list(children(blob, spc[1], spc[2]))
    digest_info = spc_kids[1]                                 # SEQUENCE { AlgorithmIdentifier, OCTET STRING digest }
    di = list(children(blob, digest_info[1], digest_info[2]))
    alg_id = list(children(blob, di[0][1], di[0][2]))
    alg = OID.get(blob[alg_id[0][1]:alg_id[0][2]])
    if alg not in ALGS:
        raise Bad("the digest algorithm of the signature is not one this checker knows")
    signed_digest = blob[di[1][1]:di[1][2]]
    spc_content_bytes = blob[spc[1]:spc[2]]
    actual, _, _ = authenticode_digest(data, ALGS[alg])
    if actual != signed_digest:
        raise Bad("the file was changed after it was signed (the digest in the signature is " + signed_digest.hex()[:16] + "..., the file's is " + actual.hex()[:16] + "...)")
    has_ts = any(m in blob for m in TS_MARKERS)
    if require_timestamp and not has_ts:
        raise Bad("the signature has no timestamp (when the certificate expires, the signature stops being accepted)")
    notes = []
    try:
        signer_infos = [p for p in parts if p[0] == 0x31][-1]
        notes, problem = details(blob, parts, content_info, signer_infos, spc_content_bytes, require_timestamp, has_ts, now)
    except (Bad, IndexError, ValueError, KeyError, struct.error, UnicodeDecodeError):
        notes, problem = ["details not read: the certificate part of this block has an encoding this checker does not understand"], None
    if problem:
        raise Bad(problem)
    return alg, has_ts, notes


def main(argv):
    # options: --require-timestamp, --details (print what was read from the certificates), --now <epoch seconds> (pretend it is that moment: for tests of expiry)
    now = None
    if "--now" in argv:
        i = argv.index("--now")
        now = float(argv[i + 1])
        argv = argv[:i] + argv[i + 2:]
    args = [a for a in argv if not a.startswith("--")]
    require_ts = "--require-timestamp" in argv
    if not args:
        sys.stderr.write(__doc__)
        return 2
    failed = 0
    for p in args:
        try:
            alg, ts, notes = check(p, require_ts, now)
            print("signature block OK (%s digest matches the file%s): %s" % (alg, ", timestamped" if ts else ", NOT timestamped", p))
            if "--details" in argv:
                for n in notes:
                    print("    " + n)
        except Bad as ex:
            failed += 1
            print("signature check FAILED for %s: %s" % (p, ex), file=sys.stderr)
        except (OSError, struct.error, IndexError) as ex:
            failed += 1
            print("signature check FAILED for %s: cannot read it as a signed PE file (%s)" % (p, ex), file=sys.stderr)
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
