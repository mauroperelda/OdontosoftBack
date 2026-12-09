#!/usr/bin/env node
/**
 * Diagnóstico de la integración de WhatsApp.
 *
 *   node scripts/check-whatsapp.js
 *
 * Lee la sección "WhatsApp" de OdontoSoft.API/appsettings.Development.json y
 * chequea, en una sola corrida, todo lo que puede fallar del lado de Meta:
 * token, número, WABA, webhook, plantillas y la lista de destinatarios de
 * prueba (que es lo que más se rompe: se vacía cada vez que se regenera el
 * token en el panel).
 *
 * NO imprime el token ni el app secret.
 */

const fs = require("fs");
const path = require("path");

const API_DIR = path.join(__dirname, "..", "OdontoSoft.API");
const CONFIG = path.join(API_DIR, "appsettings.Development.json");

// --- config (acepta comentarios, como el lector de .NET) ---
const raw = fs
  .readFileSync(CONFIG, "utf8")
  .split("\n")
  .filter((l) => !l.trim().startsWith("//"))
  .join("\n");
const cfg = JSON.parse(raw);
const wa = cfg.WhatsApp || {};

const token = wa.AccessToken;
const phoneId = wa.PhoneNumberId;
const appSecret = wa.AppSecret;
const appId = process.env.WA_APP_ID || "";
const wabaId = process.env.WA_WABA_ID || "";
const version = wa.GraphVersion || "v25.0";
const testRecipient = process.env.WA_TEST_RECIPIENT || "";
const idiomaPlantilla = wa.IdiomaPlantilla || "es_AR";

const ok = (s) => `\x1b[32m✔\x1b[0m ${s}`;
const fail = (s) => `\x1b[31m✘\x1b[0m ${s}`;
const warn = (s) => `\x1b[33m!\x1b[0m ${s}`;
const info = (s) => `  ${s}`;

async function graph(url, tokenUsed = token) {
  const sep = url.includes("?") ? "&" : "?";
  const res = await fetch(`${url}${sep}access_token=${tokenUsed}`);
  const text = await res.text();
  let json = null;
  try {
    json = JSON.parse(text);
  } catch {
    /* no json */
  }
  return { status: res.status, json, text };
}

(async () => {
  console.log(`\n\x1b[1mDiagnóstico de WhatsApp\x1b[0m  (Graph API ${version})\n`);

  if (!token || !phoneId) {
    console.log(fail("Faltan AccessToken / PhoneNumberId en el appsettings."));
    process.exit(1);
  }

  // 1 ─ Token
  const dbg = appId && appSecret
    ? await graph(
        `https://graph.facebook.com/${version}/debug_token?input_token=${token}`,
        `${appId}|${appSecret}`
      )
    : { json: null };
  console.log("── Token ───────────────────────────────");
  if (dbg.json?.data) {
    const d = dbg.json.data;
    console.log(ok(`app ${d.app_id} · ${d.type}`));
    console.log(info(`scopes: ${(d.scopes || []).join(", ")}`));
    console.log(
      info(
        `expira: ${
          d.expires_at
            ? new Date(d.expires_at * 1000).toISOString()
            : "nunca (permanente)"
        }`
      )
    );
  } else {
    console.log(warn("No se pudo leer el token (pasá WA_APP_ID y WA_APP_SECRET para ver los permisos)."));
  }

  // 2 ─ Número
  console.log("\n── Número emisor ───────────────────────");
  const num = await graph(
    `https://graph.facebook.com/${version}/${phoneId}?fields=status,display_phone_number,verified_name,quality_rating,account_mode,code_verification_status`
  );
  if (num.json?.status) {
    const n = num.json;
    console.log(ok(`${n.display_phone_number} · ${n.verified_name}`));
    console.log(info(`estado: ${n.status} · calidad: ${n.quality_rating} · ${n.account_mode}`));
    if (n.status !== "CONNECTED") {
      console.log(
        warn(
          `El número está ${n.status}: la API va a responder (#133010) Account not registered.`
        )
      );
      console.log(info("Solución: panel → Step 1: Try it out → Generate token (reactiva el número)."));
    }
  } else {
    console.log(fail(`No se pudo leer el número: ${num.json?.error?.message || num.text}`));
  }

  // 3 ─ WABA y webhook
  if (wabaId) {
    console.log("\n── WABA ────────────────────────────────");
    const waba = await graph(
      `https://graph.facebook.com/${version}/${wabaId}?fields=id,name,account_review_status,phone_numbers`
    );
    if (waba.json?.id) {
      console.log(ok(`${waba.json.name} (${waba.json.id})`));
      console.log(info(`revisión de la cuenta: ${waba.json.account_review_status}`));
      const num2 = await graph(
        `https://graph.facebook.com/${version}/${wabaId}/phone_numbers?fields=id,display_phone_number,webhook_configuration`
      );
      const pn = num2.json?.data?.[0];
      if (pn?.webhook_configuration?.application) {
        console.log(ok(`webhook: ${pn.webhook_configuration.application}`));
      } else {
        console.log(warn("La WABA no tiene webhook configurado."));
      }
    } else {
      console.log(fail(waba.json?.error?.message || "No se pudo leer la WABA."));
    }

    // 4 ─ Plantillas
    console.log("\n── Plantillas ───────────────────────────");
    const tpl = await graph(
      `https://graph.facebook.com/${version}/${wabaId}/message_templates?limit=50`
    );
    const lista = tpl.json?.data || [];
    if (!lista.length) console.log(warn("La WABA no tiene plantillas."));
    for (const t of lista) {
      const marca = t.status === "APPROVED" ? ok : warn;
      console.log(marca(`${t.name} [${t.category}] ${t.status} (${t.language})`));
    }
    const propia = lista.find((t) => t.name === wa.PlantillaRecordatorio);
    if (propia && propia.status !== "APPROVED") {
      console.log(
        warn(
          `La plantilla que usa la app ("${wa.PlantillaRecordatorio}") está ${propia.status}: no se puede enviar todavía.`
        )
      );
    }
  } else {
    console.log(
      warn("Definí WA_WABA_ID para revisar la WABA, el webhook y las plantillas.")
    );
  }

  // 5 ─ Allow-list de destinatarios (la que más se rompe)
  if (testRecipient) {
    console.log("\n── Destinatario de prueba ───────────────");
    const r = await graph(
      `https://graph.facebook.com/${version}/${phoneId}/messages`,
      token
    );
    // graph() hace GET; para el envío hay que hacer POST:
    const post = await fetch(
      `https://graph.facebook.com/${version}/${phoneId}/messages?access_token=${token}`,
      {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          messaging_product: "whatsapp",
          recipient_type: "individual",
          to: testRecipient,
          type: "template",
          template: {
            name: wa.PlantillaRecordatorio,
            language: { code: idiomaPlantilla },
          },
        }),
      }
    );
    const j = await post.json().catch(() => null);
    if (j?.messages) {
      console.log(ok(`Envío OK a ${testRecipient} (wamid ${j.messages[0].id})`));
    } else {
      const code = j?.error?.code;
      console.log(fail(`Envío a ${testRecipient} → #${code} ${j?.error?.message || ""}`));
      if (code === 131030) {
        console.log(
          info(
            "El destinatario no está en la lista de prueba (la API no puede agregarlo)."
          )
        );
        console.log(
          info(
            "Solución: panel → Step 1: Try it out → Recipient → + Add phone number → verificar con el código."
          )
        );
      } else if (code === 132001) {
        console.log(info("La plantilla no está APPROVED todavía."));
      }
    }
    void r;
  } else {
    console.log(warn("Definí WA_TEST_RECIPIENT para probar el envío de verdad."));
  }

  console.log("");
})();
