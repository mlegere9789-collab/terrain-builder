#!/usr/bin/env python3
"""Checks that a PE file (.dll, .exe, .rhp, .gha) carries an Authenticode signature block that belongs to THIS content. Standard library only.

    python3 -I verify_authenticode.py [--require-timestamp] <file> [<file> ...]

What it checks, per file:
  1. the file is a PE file with a certificate table (the signature block);
  2. the block is a PKCS#7 SignedData whose content is the Authenticode "SpcIndirectDataContent";
  3. the digest inside that content equals the Authenticode digest of the file computed here from the bytes (so the file was not changed after it was signed);
  4. with --require-timestamp: the signature carries an RFC 3161 (or Authenticode) timestamp.
What it does NOT check: the signature maths over the signer's attributes, the certificate chain, revocation, or whether any App Control / Smart App Control policy trusts the
publisher. Those are the job of `signtool verify /pa` on Windows and of the policy itself. A self-signed test certificate passes the three checks above and is trusted by nobody.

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


def check(path, require_timestamp):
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
    actual, _, _ = authenticode_digest(data, ALGS[alg])
    if actual != signed_digest:
        raise Bad("the file was changed after it was signed (the digest in the signature is " + signed_digest.hex()[:16] + "..., the file's is " + actual.hex()[:16] + "...)")
    has_ts = any(m in blob for m in TS_MARKERS)
    if require_timestamp and not has_ts:
        raise Bad("the signature has no timestamp (when the certificate expires, the signature stops being accepted)")
    return alg, has_ts


def main(argv):
    args = [a for a in argv if not a.startswith("--")]
    require_ts = "--require-timestamp" in argv
    if not args:
        sys.stderr.write(__doc__)
        return 2
    failed = 0
    for p in args:
        try:
            alg, ts = check(p, require_ts)
            print("signature block OK (%s digest matches the file%s): %s" % (alg, ", timestamped" if ts else ", NOT timestamped", p))
        except Bad as ex:
            failed += 1
            print("signature check FAILED for %s: %s" % (p, ex), file=sys.stderr)
        except (OSError, struct.error, IndexError) as ex:
            failed += 1
            print("signature check FAILED for %s: cannot read it as a signed PE file (%s)" % (p, ex), file=sys.stderr)
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
