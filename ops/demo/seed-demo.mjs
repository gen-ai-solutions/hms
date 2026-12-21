#!/usr/bin/env node
/**
 * Fills a local HMS with a made-up demo hospital through the public API, the same way people
 * would: the platform owner adds the hospital and its management account; management adds
 * departments, doctors with weekly sessions, and front-desk patients; the desk books visits.
 *
 *   node ops/demo/seed-demo.mjs
 *
 * Settings (environment variables):
 *   HMS_API       the API's address (default http://localhost:5080)
 *   HMS_OWNER_PHONE / HMS_OWNER_PASSWORD   the platform owner (defaults: the local development owner)
 *   HMS_DEMO_SLUG the demo hospital's address name (default demo-hospital-<random>)
 *
 * Every name and number is invented. Never point this at a hospital's real system.
 */
const api = process.env.HMS_API ?? "http://localhost:5080";
const ownerPhone = process.env.HMS_OWNER_PHONE ?? "03000000000";
const ownerPassword = process.env.HMS_OWNER_PASSWORD ?? "platform-dev-only-2026";
const slug = process.env.HMS_DEMO_SLUG ?? `demo-hospital-${Math.random().toString(36).slice(2, 7)}`;
const password = "demo-password-2027";

if (/^https:\/\/(?!localhost)/.test(api)) {
  console.error("This script makes demo data. Run it against a local or test system only.");
  process.exit(1);
}

/** A tiny client that keeps the session cookie, like one browser. */
function client() {
  let cookie = "";
  return async function call(method, path, body) {
    const response = await fetch(`${api}${path}`, {
      method,
      headers: { "Content-Type": "application/json", ...(cookie ? { Cookie: cookie } : {}) },
      body: body === undefined ? undefined : JSON.stringify(body),
    });
    const set = response.headers.getSetCookie().find((c) => c.startsWith("hms_session="));
    if (set) cookie = set.split(";")[0];
    const text = await response.text();
    const json = text ? JSON.parse(text) : null;
    if (!response.ok) throw new Error(`${method} ${path}: ${response.status} ${json?.code ?? ""} ${json?.detail ?? json?.title ?? ""}`);
    return json;
  };
}

let phoneCounter = Math.floor(Math.random() * 9_000_000);
const phone = () => `0349${String(1_000_000 + (phoneCounter++ % 8_999_999)).padStart(7, "0")}`;
const h = `/api/v1/h/${slug}`;

async function signIn(temporary, phoneNumber) {
  const call = client();
  await call("POST", `${h}/auth/login`, { phone: phoneNumber, password: temporary });
  await call("POST", `${h}/auth/change-password`, { currentPassword: temporary, newPassword: password });
  return call;
}

const owner = client();
await owner("POST", "/api/v1/platform/auth/login", { phone: ownerPhone, password: ownerPassword });
const hospital = await owner("POST", "/api/v1/platform/hospitals", {
  name: "Demo Hospital", slug, city: "Karachi", address: "1 Example Road", contactPhone: "02100000000",
});
const managementPhone = phone();
const account = await owner("POST", `/api/v1/platform/hospitals/${hospital.id}/management-accounts`, {
  fullName: "Demo Management", phone: managementPhone,
});
const management = await signIn(account.temporaryPassword, managementPhone);

// Weekdays and Saturday: a morning and an evening clinic, as many Pakistani hospitals run.
const days = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];
const sessions = days.flatMap((day) => [
  { day, start: "09:00", end: "13:00" },
  { day, start: "17:00", end: "20:00" },
]);

const departments = [
  { name: "General Medicine", doctors: [["Dr Demo Ahmed", "General physician", 1500], ["Dr Demo Farooq", "General physician", 1200]] },
  { name: "Paediatrics", doctors: [["Dr Demo Siddiqui", "Paediatrician", 2000]] },
  { name: "Gynaecology", doctors: [["Dr Demo Qureshi", "Gynaecologist", 2500]] },
];

const doctors = [];
let registration = 50000 + Math.floor(Math.random() * 40000);
for (const d of departments) {
  const dept = await management("POST", `${h}/admin/departments`, { name: d.name });
  for (const [fullName, specialty, fee] of d.doctors) {
    const created = await management("POST", `${h}/admin/doctors`, {
      newAccount: { fullName, phone: phone() },
      departmentId: dept.id,
      specialty,
      registrationNumber: `${registration++}-P`,
      consultationFee: fee,
      slotMinutes: 15,
    });
    await management("PUT", `${h}/admin/doctors/${created.doctor.id}/schedule`, { sessions });
    doctors.push({ id: created.doctor.id, name: fullName, phone: created.doctor.phone, temporary: created.temporaryPassword });
  }
}

const patientNames = [
  ["Demo Patient Ali", "Male", "1984-03-12"], ["Demo Patient Ayesha", "Female", "1991-07-02"],
  ["Demo Patient Bilal", "Male", "2015-11-20"], ["Demo Patient Fatima", "Female", "1978-01-30"],
  ["Demo Patient Hamza", "Male", "1966-09-14"], ["Demo Patient Sana", "Female", "1999-05-25"],
];
const patients = [];
for (const [fullName, sex, dateOfBirth] of patientNames) {
  patients.push(await management("POST", `${h}/desk/patients`, { fullName, phone: phone(), sex, dateOfBirth }));
}

// The desk books each patient into one of the next few days' free slots.
const today = new Date().toISOString().slice(0, 10);
let booked = 0;
for (const [i, patient] of patients.entries()) {
  const doctor = doctors[i % doctors.length];
  const free = await management("GET", `${h}/desk/doctors/${doctor.id}/slots?from=${today}&days=7`);
  const slot = free.days.flatMap((day) => day.slots).find((s, n) => n === i);
  if (!slot) continue;
  await management("POST", `${h}/desk/appointments`, { patientId: patient.id, doctorId: doctor.id, startsAt: slot.startsAt, reason: "Check-up" });
  booked++;
}

console.log(`Demo hospital ready: http://localhost:3000/${slug}`);
console.log(`  Management: ${managementPhone} / ${password}`);
console.log(`  Doctors (first login with the temporary password, then choose one):`);
for (const d of doctors) console.log(`    ${d.name}: ${d.phone.replace(/^\+92/, "0")} / ${d.temporary}`);
console.log(`  ${patients.length} desk patients, ${booked} appointments booked for the coming week.`);
