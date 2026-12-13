// Tarkov Appraiser - usage counter (Cloudflare Worker + D1)
//
// The program sends an anonymous signal every 10 minutes: a random ID that is created once on the PC
// and the program version (no name, no IP stored, no game data). Who sent one in the last 15 minutes
// counts as online. IDs are deleted after 8 days; only daily totals (users, peak) are kept.
//
//   POST /ping          {"id":"<32 hex chars>","v":"2.2"}  -> 204 (no content)
//   GET  /online?key=…  -> stats page in the browser, JSON otherwise (only for the author)
//
// The numbers are private: /online needs the secret ADMIN_KEY (Worker > Settings > Variables and Secrets).
// Needs a D1 database bound as "DB". The tables are created by the worker itself.

const WINDOW = 15 * 60;          // seconds: counted as online after the last signal
const COUNT_CACHE = 60;          // seconds: the online number is counted at most once a minute per server
const KEEP_IDS = 8;              // days: how long the per-day IDs are kept (for the 7-day number)
const TZ = "Europe/Berlin";      // what "today" means

let cached = { n: 0, at: 0 };
let schemaReady = false;

const CORS = {
  "Access-Control-Allow-Origin": "*",
  "Access-Control-Allow-Methods": "GET, POST, OPTIONS",
  "Access-Control-Allow-Headers": "Content-Type",
};

function json(data, status = 200, extra = {}) {
  return new Response(JSON.stringify(data), {
    status,
    headers: { "Content-Type": "application/json", ...CORS, ...extra },
  });
}

// "2026-12-13" in Berlin time, optionally some days back
function dayString(unix, daysBack = 0) {
  return new Intl.DateTimeFormat("sv-SE", { timeZone: TZ, year: "numeric", month: "2-digit", day: "2-digit" })
    .format(new Date((unix - daysBack * 86400) * 1000));
}

async function ensureSchema(env) {
  if (schemaReady) return;
  await env.DB.batch([
    env.DB.prepare("CREATE TABLE IF NOT EXISTS online (id TEXT PRIMARY KEY, seen INTEGER NOT NULL)"),
    env.DB.prepare("CREATE INDEX IF NOT EXISTS online_seen ON online(seen)"),
    env.DB.prepare("CREATE TABLE IF NOT EXISTS days (day TEXT NOT NULL, id TEXT NOT NULL, ver TEXT NOT NULL, PRIMARY KEY (day, id))"),
    env.DB.prepare("CREATE TABLE IF NOT EXISTS daily (day TEXT PRIMARY KEY, users INTEGER NOT NULL DEFAULT 0, peak INTEGER NOT NULL DEFAULT 0)"),
  ]);
  schemaReady = true;
}

async function countOnline(env, now) {
  if (now - cached.at < COUNT_CACHE) return cached.n;
  const row = await env.DB.prepare("SELECT COUNT(*) AS n FROM online WHERE seen > ?1").bind(now - WINDOW).first();
  cached = { n: row ? row.n : 0, at: now };
  return cached.n;
}

// remembers the highest number online per day
async function updatePeak(env, now) {
  const fresh = now - cached.at >= COUNT_CACHE;
  const n = await countOnline(env, now);
  if (!fresh) return;
  await env.DB.prepare(
    "INSERT INTO daily (day, users, peak) VALUES (?1, 0, ?2) ON CONFLICT(day) DO UPDATE SET peak = MAX(peak, ?2)"
  ).bind(dayString(now), n).run();
}

async function cleanup(env, now) {
  await env.DB.batch([
    env.DB.prepare("DELETE FROM online WHERE seen < ?1").bind(now - 86400),
    env.DB.prepare("DELETE FROM days WHERE day < ?1").bind(dayString(now, KEEP_IDS)),
  ]);
}

async function handlePing(request, env, ctx, now) {
  let body = {};
  try { body = await request.json(); } catch { }
  const id = String(body.id || "");
  if (!/^[a-f0-9]{32}$/.test(id)) return json({ error: "bad id" }, 400);
  let ver = String(body.v || "");
  if (!/^\d{1,2}\.\d{1,2}$/.test(ver)) ver = "old";      // 2.0 and 2.1 send no version

  const today = dayString(now);
  await env.DB.batch([
    env.DB.prepare("INSERT INTO online (id, seen) VALUES (?1, ?2) ON CONFLICT(id) DO UPDATE SET seen = ?2").bind(id, now),
    env.DB.prepare("INSERT INTO days (day, id, ver) VALUES (?1, ?2, ?3) ON CONFLICT(day, id) DO UPDATE SET ver = ?3").bind(today, id, ver),
    // users of the day = different IDs seen today (kept as a total, the IDs themselves are deleted after 8 days)
    env.DB.prepare(
      "INSERT INTO daily (day, users, peak) VALUES (?1, (SELECT COUNT(*) FROM days WHERE day = ?1), 0) " +
      "ON CONFLICT(day) DO UPDATE SET users = excluded.users"
    ).bind(today),
  ]);

  ctx.waitUntil(updatePeak(env, now));
  if (Math.random() < 0.02) ctx.waitUntil(cleanup(env, now));
  return new Response(null, { status: 204, headers: CORS });   // no number for the program
}

async function stats(env, now) {
  const today = dayString(now);
  const weekStart = dayString(now, 6);
  const monthStart = dayString(now, 29);
  const [todayRow, weekRow, recordRow, history, versions] = await env.DB.batch([
    env.DB.prepare("SELECT COUNT(*) AS n FROM days WHERE day = ?1").bind(today),
    env.DB.prepare("SELECT COUNT(DISTINCT id) AS n FROM days WHERE day >= ?1").bind(weekStart),
    env.DB.prepare("SELECT MAX(peak) AS n FROM daily"),
    env.DB.prepare("SELECT day, users, peak FROM daily WHERE day >= ?1 ORDER BY day").bind(monthStart),
    env.DB.prepare("SELECT ver, COUNT(*) AS n FROM days WHERE day = ?1 GROUP BY ver ORDER BY n DESC").bind(today),
  ]);
  const online = await countOnline(env, now);
  const byDay = Object.fromEntries(history.results.map(r => [r.day, r]));
  const days = [];
  for (let i = 29; i >= 0; i--) {
    const d = dayString(now, i);
    days.push({ day: d, users: byDay[d] ? byDay[d].users : 0, peak: byDay[d] ? byDay[d].peak : 0 });
  }
  return {
    online,
    today: todayRow.results[0].n,
    week: weekRow.results[0].n,
    record: Math.max(recordRow.results[0].n || 0, online),
    days,
    versions: versions.results.map(r => ({ v: r.ver, n: r.n })),
  };
}

export default {
  async fetch(request, env, ctx) {
    const url = new URL(request.url);
    const now = Math.floor(Date.now() / 1000);

    if (request.method === "OPTIONS") return new Response(null, { headers: CORS });

    if (url.pathname === "/ping" && request.method === "POST") {
      await ensureSchema(env);
      return handlePing(request, env, ctx, now);
    }

    if (url.pathname === "/online") {
      if (!env.ADMIN_KEY || url.searchParams.get("key") !== env.ADMIN_KEY) return json({ error: "not allowed" }, 403);
      const wantsPage = (request.headers.get("Accept") || "").includes("text/html") && url.searchParams.get("format") !== "json";
      if (wantsPage)
        return new Response(PAGE, { headers: { "Content-Type": "text/html; charset=utf-8", "Cache-Control": "no-store", "X-Robots-Tag": "noindex", "Referrer-Policy": "no-referrer" } });
      await ensureSchema(env);
      return json(await stats(env, now), 200, { "Cache-Control": "no-store" });
    }

    return new Response("Tarkov Appraiser usage counter", { headers: CORS });
  },
};

const PAGE = `<!DOCTYPE html>
<html lang="de"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<meta name="robots" content="noindex"><title>Tarkov Appraiser · Stats</title>
<link rel="icon" href="https://swear996.github.io/TarkovAppraiser/logo.png">
<style>
:root{--bg:#0d0f13;--panel:#161920;--line:#262b35;--text:#eef0f4;--muted:#9aa3b2;--gold:#e8be5a;--green:#5fbf6a}
*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--text);font:15px/1.5 "Segoe UI",system-ui,sans-serif}
main{max-width:880px;margin:0 auto;padding:28px 20px 40px}
header{display:flex;align-items:center;justify-content:space-between;gap:12px;margin-bottom:22px}
.brand{display:flex;align-items:center;gap:12px;font-size:20px;font-weight:600}.brand img{width:36px;height:36px;border-radius:8px}
.brand span{color:var(--gold)}.upd{color:var(--muted);font-size:13px}
.cards{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:12px;margin-bottom:14px}
.card,.box{background:var(--panel);border:1px solid var(--line);border-radius:12px;padding:14px 16px}
.lbl{color:var(--muted);font-size:13px}.num{font-size:34px;font-weight:600;line-height:1.2}.gold{color:var(--gold)}
.dot{display:inline-block;width:8px;height:8px;border-radius:50%;background:var(--green);margin-right:6px;box-shadow:0 0 0 0 #5fbf6a88;animation:p 2s infinite}
@keyframes p{70%{box-shadow:0 0 0 7px #5fbf6a00}100%{box-shadow:0 0 0 0 #5fbf6a00}}
.box{margin-bottom:14px}.bars{display:flex;align-items:flex-end;gap:4px;height:140px;margin-top:12px}
.bar{flex:1;background:#5a4c2a;border-radius:3px 3px 0 0;min-height:2px;position:relative}.bar.today{background:var(--gold)}
.bar:hover{background:#c9a24a}.bar:hover::after{content:attr(data-t);position:absolute;bottom:100%;left:50%;transform:translate(-50%,-6px);
background:#000;color:#fff;font-size:12px;padding:3px 7px;border-radius:6px;white-space:nowrap}
.axis{display:flex;justify-content:space-between;color:#6c7483;font-size:12px;margin-top:6px}
.stack{display:flex;height:14px;border-radius:7px;overflow:hidden;margin:12px 0 10px;background:#22262f}
.legend{display:flex;flex-wrap:wrap;gap:16px;font-size:13px;color:#c7ccd6}.sw{display:inline-block;width:9px;height:9px;border-radius:2px;margin-right:6px}
.err{color:#e07a6a;font-size:13px}
@media(max-width:640px){.cards{grid-template-columns:repeat(2,minmax(0,1fr))}}
</style></head><body><main>
<header><div class="brand"><img src="https://swear996.github.io/TarkovAppraiser/logo.png" alt="">Tarkov Appraiser <span>Stats</span></div>
<div class="upd" id="upd">lädt …</div></header>
<div class="cards">
<div class="card"><div class="lbl"><span class="dot"></span>Jetzt online</div><div class="num gold" id="online">–</div></div>
<div class="card"><div class="lbl">Heute</div><div class="num" id="today">–</div></div>
<div class="card"><div class="lbl">7 Tage</div><div class="num" id="week">–</div></div>
<div class="card"><div class="lbl">Rekord gleichzeitig</div><div class="num" id="record">–</div></div>
</div>
<div class="box"><div class="lbl">Nutzer pro Tag · letzte 30 Tage</div><div class="bars" id="bars"></div>
<div class="axis"><span id="a0"></span><span id="a1"></span></div></div>
<div class="box"><div class="lbl">Versionen (heute)</div><div class="stack" id="stack"></div><div class="legend" id="legend"></div></div>
</main>
<script>
const key=new URLSearchParams(location.search).get("key")||"";
const colors=["#e8be5a","#a8873c","#6e5b2e","#4a5160","#363b46"];
let last=0;
const fmt=d=>new Date(d+"T12:00:00").toLocaleDateString("de-DE",{day:"numeric",month:"short"});
function el(t,c){const e=document.createElement(t);if(c)e.className=c;return e}
async function load(){
  try{
    const r=await fetch("/online?format=json&key="+encodeURIComponent(key),{cache:"no-store"});
    if(!r.ok)throw new Error("HTTP "+r.status);
    const s=await r.json();
    for(const k of["online","today","week","record"])document.getElementById(k).textContent=s[k].toLocaleString("de-DE");
    const max=Math.max(1,...s.days.map(d=>d.users)),bars=document.getElementById("bars");bars.replaceChildren();
    s.days.forEach((d,i)=>{const b=el("div","bar"+(i===s.days.length-1?" today":""));b.style.height=(d.users/max*100)+"%";
      b.dataset.t=fmt(d.day)+": "+d.users+" Nutzer · Spitze "+d.peak;bars.appendChild(b)});
    document.getElementById("a0").textContent=fmt(s.days[0].day);document.getElementById("a1").textContent="heute";
    const tot=s.versions.reduce((a,v)=>a+v.n,0)||1,st=document.getElementById("stack"),lg=document.getElementById("legend");
    st.replaceChildren();lg.replaceChildren();
    s.versions.forEach((v,i)=>{const c=colors[Math.min(i,colors.length-1)],p=Math.round(v.n/tot*100);
      const seg=el("div");seg.style.cssText="width:"+(v.n/tot*100)+"%;background:"+c;st.appendChild(seg);
      const it=el("span"),sw=el("span","sw");sw.style.background=c;it.appendChild(sw);
      it.appendChild(document.createTextNode((v.v==="old"?"2.1 oder älter":v.v)+" · "+v.n+" ("+p+" %)"));lg.appendChild(it)});
    if(!s.versions.length)lg.textContent="Heute noch niemand.";
    last=Date.now();tick();
  }catch(e){document.getElementById("upd").innerHTML='<span class="err">Fehler: '+String(e.message).replace(/[<>&]/g,"")+'</span>'}
}
function tick(){if(!last)return;const s=Math.round((Date.now()-last)/1000);
  document.getElementById("upd").textContent="aktualisiert vor "+(s<60?s+" s":Math.floor(s/60)+" min")}
load();setInterval(load,60000);setInterval(tick,1000);
</script></body></html>`;
