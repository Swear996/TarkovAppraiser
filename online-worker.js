// Tarkov Appraiser 2.7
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
//
// Backup copy of the tarkov.dev data files (used by the program only when json.tarkov.dev does not answer):
//   GET  /data/<mode>/<file>         e.g. /data/regular/items, /data/pve/items_de  -> the saved copy
//   GET  /data-status?key=…          -> which files are saved and how old they are
//   GET  /data-refresh?key=…         -> runs one update round now (to fill the copy for the first time)
// Needs a KV namespace bound as "DATA" and a Cron Trigger (every 30 minutes: */30 * * * *).
// Stays within the free plan: each round fetches at most 1 big file (items / maps) + 10 small files,
// price files are renewed every 3 hours, all other files once a day (about 185 KV writes a day, 177 MB in total).

const WINDOW = 15 * 60;          // seconds: counted as online after the last signal
const COUNT_CACHE = 60;          // seconds: the online number is counted at most once a minute per server
const KEEP_IDS = 8;              // days: how long the per-day IDs are kept (for the 7-day number)
const TZ = "Europe/Berlin";      // what "today" means

// ---- backup copy of json.tarkov.dev ----
const DATA_SOURCE = "https://json.tarkov.dev/";
const MODES = ["regular", "pve", "pvp-season"];
const LANGS = ["en", "de", "ru", "fr", "es", "it", "pl", "pt", "cs", "hu", "ro", "sk", "tr", "ja", "ko", "zh"];
const PRICES_EVERY = 3 * 3600;   // seconds: price files ("items")
const OTHER_EVERY = 24 * 3600;   // seconds: all other files (names, maps, barters, crafts, hideout, traders)
const RETRY_MISSING = 24 * 3600; // a file tarkov.dev does not have is asked for again after a day
const SMALL_PER_ROUND = 10;

function dataFiles() {
  const files = [];
  for (const m of MODES) {
    files.push(m + "/items");
    for (const f of ["traders", "maps", "barters", "crafts", "hideout"]) files.push(m + "/" + f);
    for (const l of LANGS) for (const f of ["items", "maps", "hideout"]) files.push(m + "/" + f + "_" + l);
  }
  return files;
}
const DATA_FILES = new Set(dataFiles());
const isPrices = f => /\/items$/.test(f);
const isBig = f => /\/(items|maps)$/.test(f);   // 9-18 MB: at most one of them per round

async function savedTimes(env) {
  const times = {};
  let cursor;
  do {
    const page = await env.DATA.list({ cursor });
    for (const k of page.keys) times[k.name] = k.metadata || {};
    cursor = page.list_complete ? undefined : page.cursor;
  } while (cursor);
  return times;
}

// one update round: the stalest files that are due, at most 1 big + SMALL_PER_ROUND small ones
async function refreshData(env) {
  const now = Math.floor(Date.now() / 1000);
  const times = await savedTimes(env);
  const due = [...DATA_FILES]
    .map(f => {
      const m = times[f];
      const age = m && m.t ? now - m.t : Infinity;
      const every = m && m.missing ? RETRY_MISSING : isPrices(f) ? PRICES_EVERY : OTHER_EVERY;
      return { f, age, due: age >= every };
    })
    .filter(x => x.due)
    .sort((a, b) => b.age - a.age);
  const pick = [...due.filter(x => isBig(x.f)).slice(0, 1), ...due.filter(x => !isBig(x.f)).slice(0, SMALL_PER_ROUND)];
  const done = [];
  for (const { f } of pick) {
    try {
      const resp = await fetch(DATA_SOURCE + f, { headers: { "User-Agent": "TarkovAppraiser-backup" } });
      if (resp.status === 404) {
        await env.DATA.put(f, "", { metadata: { t: now, missing: true } });
        done.push(f + " (not on tarkov.dev)");
        continue;
      }
      if (!resp.ok) { done.push(f + " HTTP " + resp.status); continue; }
      await env.DATA.put(f, resp.body, { metadata: { t: now } });   // streamed, not parsed (little CPU time)
      done.push(f);
    } catch (e) {
      done.push(f + " error: " + e.message);
    }
  }
  return { updated: done, stillDue: due.length - pick.length };
}

async function dataStatus(env) {
  const now = Math.floor(Date.now() / 1000);
  const times = await savedTimes(env);
  const files = [...DATA_FILES].map(f => {
    const m = times[f];
    return { file: f, hoursOld: m && m.t ? Math.round((now - m.t) / 360) / 10 : null, missing: !!(m && m.missing) };
  });
  return {
    saved: files.filter(x => x.hoursOld !== null && !x.missing).length,
    notOnTarkovDev: files.filter(x => x.missing).length,
    notYet: files.filter(x => x.hoursOld === null).length,
    total: files.length,
    files,
  };
}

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
  const n = await countOnline(env, now);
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
  const [todayRow, weekRow, recordRow, history, versions, monthRows, allDays] = await env.DB.batch([
    env.DB.prepare("SELECT COUNT(*) AS n FROM days WHERE day = ?1").bind(today),
    env.DB.prepare("SELECT COUNT(DISTINCT id) AS n FROM days WHERE day >= ?1").bind(weekStart),
    env.DB.prepare("SELECT MAX(peak) AS n FROM daily"),
    env.DB.prepare("SELECT day, users, peak FROM daily WHERE day >= ?1 ORDER BY day").bind(monthStart),
    env.DB.prepare("SELECT ver, COUNT(*) AS n FROM days WHERE day = ?1 GROUP BY ver ORDER BY n DESC").bind(today),
    // every month so far: average users per day, best day, highest number online at once
    env.DB.prepare("SELECT substr(day, 1, 7) AS m, ROUND(AVG(users), 1) AS avg, MAX(users) AS best, MAX(peak) AS peak, COUNT(*) AS n " +
                   "FROM daily GROUP BY m ORDER BY m"),
    // every single day (one small row per day, for the days of a month)
    env.DB.prepare("SELECT day, users, peak FROM daily ORDER BY day"),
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
    months: monthRows.results.map(r => ({ month: r.m, avg: r.avg, best: r.best, peak: r.peak, days: r.n })),
    thisMonth: today.slice(0, 7),
    today_: today,
    allDays: allDays.results.map(r => [r.day, r.users, r.peak]),
  };
}

export default {
  // Cron Trigger (every 30 minutes): renews the backup copy of the tarkov.dev files
  async scheduled(event, env, ctx) {
    if (env.DATA) ctx.waitUntil(refreshData(env));
  },

  async fetch(request, env, ctx) {
    const url = new URL(request.url);
    const now = Math.floor(Date.now() / 1000);

    if (request.method === "OPTIONS") return new Response(null, { headers: CORS });

    // backup copy of a tarkov.dev data file
    if (url.pathname.startsWith("/data/") && request.method === "GET") {
      const file = url.pathname.slice(6);
      if (!env.DATA || !DATA_FILES.has(file)) return json({ error: "unknown file" }, 404);
      const { value, metadata } = await env.DATA.getWithMetadata(file, { type: "stream" });
      if (!value || (metadata && metadata.missing)) return json({ error: "not saved yet" }, 404);
      return new Response(value, {
        headers: {
          "Content-Type": "application/json; charset=utf-8",
          "Cache-Control": "public, max-age=600",
          "X-Saved-At": metadata && metadata.t ? new Date(metadata.t * 1000).toISOString() : "",
          ...CORS,
        },
      });
    }

    if (url.pathname === "/data-status" || url.pathname === "/data-refresh") {
      if (!env.ADMIN_KEY || url.searchParams.get("key") !== env.ADMIN_KEY) return json({ error: "not allowed" }, 403);
      if (!env.DATA) return json({ error: "no KV namespace bound as DATA" }, 500);
      const result = url.pathname === "/data-refresh" ? await refreshData(env) : await dataStatus(env);
      return json(result, 200, { "Cache-Control": "no-store" });
    }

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
<link rel="icon" href="https://swear996.github.io/logo.png">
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
.axis.m span{flex:1;text-align:center}.bar.empty{background:#2a2e37}
.bar:hover::after{z-index:5}.bar.l::after{left:0;transform:translate(0,-6px)}.bar.r::after{left:auto;right:0;transform:translate(0,-6px)}
.head{display:flex;justify-content:space-between;align-items:center;gap:10px;flex-wrap:wrap}
.tabs{display:flex;gap:4px;background:#0f1115;border-radius:8px;padding:3px}
.tabs button{border:0;background:none;color:var(--muted);font:600 12px inherit;padding:5px 11px;border-radius:6px;cursor:pointer}
.tabs button.on{background:#262b35;color:var(--text)}
.bars.click .bar:not(.empty){cursor:pointer}.hint{color:#6c7483;font-size:12px;margin-top:8px}
.back{border:0;background:none;color:var(--gold);font:600 13px inherit;cursor:pointer;padding:0 8px 0 0}
.stack{display:flex;height:14px;border-radius:7px;overflow:hidden;margin:12px 0 10px;background:#22262f}
.legend{display:flex;flex-wrap:wrap;gap:16px;font-size:13px;color:#c7ccd6}.sw{display:inline-block;width:9px;height:9px;border-radius:2px;margin-right:6px}
.err{color:#e07a6a;font-size:13px}
@media(max-width:640px){.cards{grid-template-columns:repeat(2,minmax(0,1fr))}}
</style></head><body><main>
<header><div class="brand"><img src="https://swear996.github.io/logo.png" alt="">Tarkov Appraiser <span>Stats</span></div>
<div class="upd" id="upd">lädt …</div></header>
<div class="cards">
<div class="card"><div class="lbl"><span class="dot"></span>Jetzt online</div><div class="num gold" id="online">–</div></div>
<div class="card"><div class="lbl">Heute</div><div class="num" id="today">–</div></div>
<div class="card"><div class="lbl">7 Tage</div><div class="num" id="week">–</div></div>
<div class="card"><div class="lbl">Rekord gleichzeitig</div><div class="num" id="record">–</div></div>
</div>
<div class="box"><div class="head"><div class="lbl" id="chartTitle">Nutzer pro Tag · letzte 30 Tage</div><div class="tabs" id="tabs"></div></div>
<div class="bars" id="bars"></div><div class="axis" id="axis"></div><div class="hint" id="hint"></div></div>
<div class="box"><div class="lbl">Versionen (heute)</div><div class="stack" id="stack"></div><div class="legend" id="legend"></div></div>
</main>
<script>
const key=new URLSearchParams(location.search).get("key")||"";
const colors=["#e8be5a","#a8873c","#6e5b2e","#4a5160","#363b46"];
let last=0;
const fmt=d=>new Date(d+"T12:00:00").toLocaleDateString("de-DE",{day:"numeric",month:"short"});
function el(t,c){const e=document.createElement(t);if(c)e.className=c;return e}
const MON=["Jan","Feb","Mär","Apr","Mai","Jun","Jul","Aug","Sep","Okt","Nov","Dez"];
const MONL=["Januar","Februar","März","April","Mai","Juni","Juli","August","September","Oktober","November","Dezember"];
let data=null,view="30";
try{view=localStorage.getItem("taView")||"30"}catch(e){}
function setView(v){view=v;try{localStorage.setItem("taView",v)}catch(e){}drawChart()}
function drawChart(){
  if(!data)return;
  const years=[...new Set((data.months||[]).map(m=>m.month.slice(0,4)))];
  if(!years.includes(data.thisMonth.slice(0,4)))years.push(data.thisMonth.slice(0,4));
  years.sort();
  if(view!=="30"&&!years.includes(view.slice(0,4)))view="30";
  const tabs=document.getElementById("tabs");tabs.replaceChildren();
  for(const v of["30",...years]){const b=el("button",v===view.slice(0,v.length)&&(v!=="30"||view==="30")?"on":"");b.textContent=v==="30"?"30 Tage":v;b.onclick=()=>setView(v);tabs.appendChild(b)}
  const bars=document.getElementById("bars"),axis=document.getElementById("axis"),hint=document.getElementById("hint");
  bars.replaceChildren();axis.replaceChildren();bars.className="bars";hint.textContent="";
  const title=document.getElementById("chartTitle");title.replaceChildren();
  if(view.length===7){ monthView(bars,axis,title);return; }
  if(view==="30"){
    title.textContent="Nutzer pro Tag · letzte 30 Tage";axis.className="axis";
    const max=Math.max(1,...data.days.map(d=>d.users));
    data.days.forEach((d,i)=>{const b=el("div","bar"+(i===data.days.length-1?" today":""));b.style.height=(d.users/max*100)+"%";
      b.dataset.t=fmt(d.day)+": "+d.users+" Nutzer · Spitze "+d.peak;bars.appendChild(b)});
    const a0=el("span"),a1=el("span");a0.textContent=fmt(data.days[0].day);a1.textContent="heute";axis.append(a0,a1);
    edges(bars);return;
  }
  title.textContent="Ø Nutzer pro Tag · "+view+" nach Monaten";axis.className="axis m";bars.className="bars click";
  hint.textContent="Monat anklicken für die einzelnen Tage";
  const byM=Object.fromEntries((data.months||[]).map(m=>[m.month,m]));
  const list=MON.map((_,i)=>byM[view+"-"+String(i+1).padStart(2,"0")]);
  const max=Math.max(1,...list.map(m=>m?m.avg:0));
  list.forEach((m,i)=>{const key=view+"-"+String(i+1).padStart(2,"0");
    const b=el("div","bar"+(!m?" empty":key===data.thisMonth?" today":""));b.style.height=m?(m.avg/max*100)+"%":"2px";
    b.dataset.t=MONL[i]+" "+view+(m?": Ø "+m.avg.toLocaleString("de-DE")+" Nutzer/Tag · bester Tag "+m.best+" · Spitze "+m.peak+" gleichzeitig"+(m.days<28?" ("+m.days+" Tage mit Daten)":""):": keine Daten");
    if(m)b.onclick=()=>setView(key);
    bars.appendChild(b);const a=el("span");a.textContent=MON[i];axis.appendChild(a)});
  edges(bars);
}
// the single days of one month ("2026-12")
function monthView(bars,axis,title){
  const y=view.slice(0,4),mi=+view.slice(5,7)-1,n=new Date(+y,mi+1,0).getDate();
  const back=el("button","back");back.textContent="\u2039 "+y;back.onclick=()=>setView(y);
  title.append(back,document.createTextNode("Nutzer pro Tag · "+MONL[mi]+" "+y));
  const byD=Object.fromEntries((data.allDays||[]).map(d=>[d[0],d]));
  const list=[];for(let d=1;d<=n;d++){const k=view+"-"+String(d).padStart(2,"0");list.push([k,byD[k]])}
  const max=Math.max(1,...list.map(x=>x[1]?x[1][1]:0));
  list.forEach(([k,d],i)=>{const b=el("div","bar"+(!d?" empty":k===data.today_?" today":""));b.style.height=d?(d[1]/max*100)+"%":"2px";
    b.dataset.t=fmt(k)+(d?": "+d[1]+" Nutzer · Spitze "+d[2]+" gleichzeitig":": keine Daten");bars.appendChild(b)});
  axis.className="axis";const a0=el("span"),a1=el("span"),a2=el("span");a0.textContent="1.";a1.textContent="15.";a2.textContent=n+".";axis.append(a0,a1,a2);
  edges(bars);
}
// hover text of the outer bars opens towards the middle (stays inside the page)
function edges(bars){const n=bars.children.length;[...bars.children].forEach((b,i)=>{if(i<n*0.3)b.classList.add("l");else if(i>=n*0.7)b.classList.add("r")})}
async function load(){
  try{
    const r=await fetch("/online?format=json&key="+encodeURIComponent(key),{cache:"no-store"});
    if(!r.ok)throw new Error("HTTP "+r.status);
    const s=await r.json();
    for(const k of["online","today","week","record"])document.getElementById(k).textContent=s[k].toLocaleString("de-DE");
    data=s;drawChart();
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
