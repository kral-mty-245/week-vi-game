// WeeK VI - Cloud Code script: sends a push notification (private message) to another player's phone.
// The Firebase service account JSON is kept in Unity Secret Manager as FCM_SERVICE_ACCOUNT (Cloud Code access allowed);
// it never reaches the game. FCM HTTP v1 needs a short-lived OAuth token, minted here from that account.
const { DataApi } = require("@unity-services/cloud-save-1.4");
const axios = require("axios-1.6");

const b64url = (buf) => Buffer.from(buf).toString("base64").replace(/=+$/, "").replace(/\+/g, "-").replace(/\//g, "_");

// Pure-JS RS256 fallback (SHA-256 + PKCS#1 v1.5 with BigInt) for runtimes without Web Crypto.
function sha256(bytes) {
  const K = [0x428a2f98,0x71374491,0xb5c0fbcf,0xe9b5dba5,0x3956c25b,0x59f111f1,0x923f82a4,0xab1c5ed5,0xd807aa98,0x12835b01,0x243185be,0x550c7dc3,0x72be5d74,0x80deb1fe,0x9bdc06a7,0xc19bf174,0xe49b69c1,0xefbe4786,0x0fc19dc6,0x240ca1cc,0x2de92c6f,0x4a7484aa,0x5cb0a9dc,0x76f988da,0x983e5152,0xa831c66d,0xb00327c8,0xbf597fc7,0xc6e00bf3,0xd5a79147,0x06ca6351,0x14292967,0x27b70a85,0x2e1b2138,0x4d2c6dfc,0x53380d13,0x650a7354,0x766a0abb,0x81c2c92e,0x92722c85,0xa2bfe8a1,0xa81a664b,0xc24b8b70,0xc76c51a3,0xd192e819,0xd6990624,0xf40e3585,0x106aa070,0x19a4c116,0x1e376c08,0x2748774c,0x34b0bcb5,0x391c0cb3,0x4ed8aa4a,0x5b9cca4f,0x682e6ff3,0x748f82ee,0x78a5636f,0x84c87814,0x8cc70208,0x90befffa,0xa4506ceb,0xbef9a3f7,0xc67178f2];
  const H = [0x6a09e667,0xbb67ae85,0x3c6ef372,0xa54ff53a,0x510e527f,0x9b05688c,0x1f83d9ab,0x5be0cd19];
  const l = bytes.length, bitLen = l * 8, n = ((l + 9 + 63) >> 6) << 6;
  const m = new Uint8Array(n); m.set(bytes); m[l] = 0x80;
  for (let i = 0; i < 8; i++) m[n - 1 - i] = Math.floor(bitLen / Math.pow(2, 8 * i)) & 0xff;
  const w = new Array(64);
  const r = (x, c) => (x >>> c) | (x << (32 - c));
  for (let o = 0; o < n; o += 64) {
    for (let i = 0; i < 16; i++) w[i] = (m[o + 4 * i] << 24) | (m[o + 4 * i + 1] << 16) | (m[o + 4 * i + 2] << 8) | m[o + 4 * i + 3];
    for (let i = 16; i < 64; i++) {
      const s0 = r(w[i - 15], 7) ^ r(w[i - 15], 18) ^ (w[i - 15] >>> 3), s1 = r(w[i - 2], 17) ^ r(w[i - 2], 19) ^ (w[i - 2] >>> 10);
      w[i] = (w[i - 16] + s0 + w[i - 7] + s1) | 0;
    }
    let [a, b, c, d, e, f, g, h] = H;
    for (let i = 0; i < 64; i++) {
      const t1 = (h + (r(e, 6) ^ r(e, 11) ^ r(e, 25)) + ((e & f) ^ (~e & g)) + K[i] + w[i]) | 0;
      const t2 = ((r(a, 2) ^ r(a, 13) ^ r(a, 22)) + ((a & b) ^ (a & c) ^ (b & c))) | 0;
      h = g; g = f; f = e; e = (d + t1) | 0; d = c; c = b; b = a; a = (t1 + t2) | 0;
    }
    H[0] = (H[0] + a) | 0; H[1] = (H[1] + b) | 0; H[2] = (H[2] + c) | 0; H[3] = (H[3] + d) | 0;
    H[4] = (H[4] + e) | 0; H[5] = (H[5] + f) | 0; H[6] = (H[6] + g) | 0; H[7] = (H[7] + h) | 0;
  }
  const out = new Uint8Array(32);
  for (let i = 0; i < 8; i++) { out[4 * i] = H[i] >>> 24; out[4 * i + 1] = (H[i] >>> 16) & 255; out[4 * i + 2] = (H[i] >>> 8) & 255; out[4 * i + 3] = H[i] & 255; }
  return out;
}
function derInts(der) {
  // walks PKCS#8 -> RSAPrivateKey and returns its INTEGERs [version, n, e, d, ...]
  let p = 0;
  const len = () => { let b = der[p++]; if (b < 0x80) return b; let k = b & 0x7f, v = 0; while (k--) v = v * 256 + der[p++]; return v; };
  const ints = [];
  const walk = (end) => {
    while (p < end) {
      const tag = der[p++], L = len(), s = p;
      if (tag === 0x30) walk(s + L);
      else if (tag === 0x04) walk(s + L);
      else { if (tag === 0x02) { let v = 0n; for (let i = s; i < s + L; i++) v = (v << 8n) | BigInt(der[i]); ints.push(v); } p = s + L; }
    }
  };
  walk(der.length);
  return ints.slice(-9);   // RSAPrivateKey is the last SEQUENCE of 9 integers
}
function modPow(b, e, m) { let r = 1n; b %= m; while (e > 0n) { if (e & 1n) r = (r * b) % m; e >>= 1n; b = (b * b) % m; } return r; }
function rs256Js(pem, data) {
  const der = Buffer.from(pem.replace(/-----[^-]+-----/g, "").replace(/\s+/g, ""), "base64");
  const k = derInts(der); const n = k[1], d = k[3];
  const nLen = Math.ceil(n.toString(16).length / 2);
  const prefix = Buffer.from("3031300d060960864801650304020105000420", "hex");
  const t = Buffer.concat([prefix, Buffer.from(sha256(Buffer.from(data)))]);
  const em = Buffer.alloc(nLen, 0xff); em[0] = 0; em[1] = 1; em[nLen - t.length - 1] = 0; t.copy(em, nLen - t.length);
  let s = modPow(BigInt("0x" + em.toString("hex")), d, n).toString(16);
  while (s.length < nLen * 2) s = "0" + s;
  return Buffer.from(s, "hex");
}

// RS256 with the runtime's Web Crypto (Cloud Code has no require("crypto"))
async function rs256(pem, data) {
  const der = Buffer.from(pem.replace(/-----[^-]+-----/g, "").replace(/\s+/g, ""), "base64");
  const subtle = globalThis.crypto && globalThis.crypto.subtle;
  if (!subtle) return rs256Js(pem, data);
  const key = await subtle.importKey("pkcs8", der, { name: "RSASSA-PKCS1-v1_5", hash: "SHA-256" }, false, ["sign"]);
  return Buffer.from(await subtle.sign("RSASSA-PKCS1-v1_5", key, Buffer.from(data)));
}

async function accessToken(sa) {
  const now = Math.floor(Date.now() / 1000);
  const head = b64url(JSON.stringify({ alg: "RS256", typ: "JWT" }));
  const claim = b64url(JSON.stringify({
    iss: sa.client_email,
    scope: "https://www.googleapis.com/auth/firebase.messaging",
    aud: "https://oauth2.googleapis.com/token",
    iat: now,
    exp: now + 3600,
  }));
  const jwt = head + "." + claim + "." + b64url(await rs256(sa.private_key, head + "." + claim));
  const res = await axios.post("https://oauth2.googleapis.com/token",
    "grant_type=" + encodeURIComponent("urn:ietf:params:oauth:grant-type:jwt-bearer") + "&assertion=" + jwt,
    { headers: { "Content-Type": "application/x-www-form-urlencoded" } });
  return res.data.access_token;
}

module.exports = async ({ params, context, logger, secretManager }) => {
  // diagnostics: what the runtime offers (no data touched)
  if (params.target === "__probe") {
    const out = { subtle: !!(globalThis.crypto && globalThis.crypto.subtle), node: typeof process !== "undefined" ? process.version : "?", buffer: typeof Buffer, bigint: typeof BigInt };
    // signs "a.b" with a throwaway test key passed in body, so the signer can be checked offline
    if (String(params.body || "").indexOf("PRIVATE KEY") >= 0) out.sig = b64url(await rs256(String(params.body), "a.b"));
    // checks that the Firebase key in Secret Manager works with Google (the token itself is never returned)
    if (params.body === "oauth") {
      try { const sa = JSON.parse((await secretManager.getSecret("FCM_SERVICE_ACCOUNT")).value); out.project = sa.project_id; out.oauth = !!(await accessToken(sa)); }
      catch (err) { out.oauth = false; out.error = String(err.response && err.response.data ? JSON.stringify(err.response.data) : err.message).slice(0, 200); }
    }
    return out;
  }
  const target = String(params.target || "");
  if (!/^[A-Za-z0-9_-]{6,64}$/.test(target) || target === context.playerId) return { ok: false, reason: "bad target" };
  const title = String(params.title || "WeeK VI").slice(0, 60);
  const body = String(params.body || "").slice(0, 160);

  const api = new DataApi(context);
  const projectId = context.projectId;

  // at most one push per sender -> receiver every 8 seconds (no spamming someone's phone)
  const rateKey = (context.playerId + "_" + target).slice(0, 250);
  try {
    const r = await api.getPrivateCustomItems(projectId, "pushrate", [rateKey]);
    const last = r.data.results && r.data.results.length ? Number(r.data.results[0].value) : 0;
    if (Date.now() - last < 8000) return { ok: false, reason: "rate" };
    await api.setPrivateCustomItem(projectId, "pushrate", { key: rateKey, value: Date.now() });
  } catch (err) {
    logger.warning("rate check failed", { "error.message": err.message });
  }

  let token;
  try {
    const t = await api.getPrivateCustomItems(projectId, "pushtokens", [target]);
    token = t.data.results && t.data.results.length ? t.data.results[0].value : null;
  } catch (err) {
    logger.error("token lookup failed", { "error.message": err.message });
    return { ok: false, reason: "lookup" };
  }
  if (!token) return { ok: false, reason: "no device" };

  try {
    const secret = await secretManager.getSecret("FCM_SERVICE_ACCOUNT");
    const sa = JSON.parse(secret.value);
    const bearer = await accessToken(sa);
    await axios.post("https://fcm.googleapis.com/v1/projects/" + sa.project_id + "/messages:send", {
      message: {
        token: token,
        notification: { title: title, body: body },
        android: { priority: "high", notification: { channel_id: "week_messages", sound: "default" } },
        data: { type: "dm", from: context.playerId },
      },
    }, { headers: { Authorization: "Bearer " + bearer } });
    return { ok: true };
  } catch (err) {
    const status = err.response ? err.response.status : 0;
    const detail = err.response && err.response.data ? JSON.stringify(err.response.data).slice(0, 300) : err.message;
    // the phone uninstalled the game / the token expired: forget it
    if (status === 404 || detail.indexOf("UNREGISTERED") >= 0) {
      try { await api.deletePrivateCustomItem(projectId, "pushtokens", target); } catch (e) { /* ignore */ }
    }
    logger.error("push failed", { "error.message": detail, status: status });
    return { ok: false, reason: "send failed " + status };
  }
};

module.exports.params = {
  target: { type: "String", required: true },
  title: { type: "String", required: true },
  body: { type: "String", required: true },
};
