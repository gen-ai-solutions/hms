import { Badge } from "@/components/ui";
import { fill, type Messages } from "@/i18n";
import type { Diagnosis, PatientProfile, PrescriptionLine, Vitals } from "@/lib/api/types";
import { formatDate } from "@/lib/format";
import { vitalFields } from "@/lib/visit-form";

type T = Pick<Messages, "visits" | "records">;

/** The parts of a visit both doctors and patients read. Clinical notes are passed only on doctors' pages. */
export function VisitBody({ t, vitals, bmi, complaint, notes, diagnoses, prescription, advice, followUpDate, followUpNote, addenda }: {
  t: T;
  vitals: Vitals | null;
  bmi?: number | null;
  complaint: string | null;
  notes?: string | null;
  diagnoses: Diagnosis[];
  prescription: PrescriptionLine[];
  advice: string | null;
  followUpDate: string | null;
  followUpNote: string | null;
  addenda: { at: string; text: string; by?: string }[];
}) {
  const shown = vitalFields.filter((f) => vitals?.[f] !== null && vitals?.[f] !== undefined);
  return (
    <div className="flex flex-col gap-4 text-sm">
      {shown.length > 0 && (
        <dl className="grid gap-x-6 gap-y-1 sm:grid-cols-2">
          {shown.map((f) => (
            <div key={f} className="flex justify-between gap-2">
              <dt className="text-zinc-500">{t.visits[f]}</dt>
              <dd className="font-medium tabular-nums">{vitals?.[f]}</dd>
            </div>
          ))}
          {bmi ? <div className="text-zinc-500">{fill(t.visits.bmi, { value: bmi })}</div> : null}
        </dl>
      )}
      {complaint && (
        <div><h3 className="font-semibold">{t.visits.chiefComplaint}</h3><p className="whitespace-pre-line">{complaint}</p></div>
      )}
      {notes && (
        <div><h3 className="font-semibold">{t.visits.clinicalNotes}</h3><p className="whitespace-pre-line">{notes}</p></div>
      )}
      {diagnoses.length > 0 && (
        <div>
          <h3 className="font-semibold">{t.visits.diagnoses}</h3>
          <ul className="list-disc ps-5">
            {diagnoses.map((d, i) => <li key={i}>{d.description}{d.code && <span className="text-zinc-500"> ({d.code})</span>}</li>)}
          </ul>
        </div>
      )}
      {prescription.length > 0 && (
        <div>
          <h3 className="font-semibold">{t.visits.prescription}</h3>
          <ol className="list-decimal ps-5" data-testid="prescription">
            {prescription.map((p, i) => (
              <li key={i}>
                <span className="font-medium">{p.medicine}</span>: {p.dose}, {p.frequency}
                {p.durationDays ? `, ${p.durationDays} ${t.visits.durationDays.toLowerCase()}` : ""}
                {p.instructions && <span className="block text-zinc-500">{p.instructions}</span>}
                {p.allergyOverrideReason && <span className="block text-amber-700">{t.visits.allergyOverride}: {p.allergyOverrideReason}</span>}
              </li>
            ))}
          </ol>
        </div>
      )}
      {advice && (
        <div><h3 className="font-semibold">{t.visits.advice}</h3><p className="whitespace-pre-line">{advice}</p></div>
      )}
      {followUpDate && (
        <p><span className="font-semibold">{t.visits.followUpDate}:</span> {formatDate(`${followUpDate}T12:00:00Z`, "UTC")}{followUpNote && `, ${followUpNote}`}</p>
      )}
      {addenda.length > 0 && (
        <div>
          <h3 className="font-semibold">{t.visits.addenda}</h3>
          <ul className="flex flex-col gap-1">
            {addenda.map((a, i) => (
              <li key={i}>
                {a.at && <span className="text-zinc-500">{a.at}{a.by && ` · ${a.by}`}: </span>}
                {a.text}
              </li>
            ))}
          </ul>
        </div>
      )}
    </div>
  );
}

/** Who the patient is, with allergies shown first so nobody prescribes without seeing them. */
export function PatientBanner({ patient, t }: { patient: PatientProfile; t: Pick<Messages, "visits" | "records" | "sex"> }) {
  return (
    <div className="flex flex-col gap-2 rounded-lg border border-zinc-200 p-4 text-sm dark:border-zinc-800" data-testid="patient-banner">
      <p className="text-base font-semibold">
        {patient.fullName} <span className="font-normal text-zinc-500">· {patient.medicalRecordNumber} · {t.records.age}: {patient.age} · {t.sex[patient.sex]}</span>
      </p>
      {patient.bloodGroup && <p>{t.visits.bloodGroup}: {patient.bloodGroup}</p>}
      <div className="flex flex-wrap items-center gap-1">
        <span className="font-semibold">{t.visits.allergies}:</span>
        {patient.allergies.length > 0 ? (
          patient.allergies.map((a) => <Badge key={a.code + (a.description ?? "")} tone="bad">{a.description ?? a.name} · {a.severity}</Badge>)
        ) : patient.noKnownAllergies ? (
          <Badge tone="good">{t.visits.noKnownAllergies}</Badge>
        ) : (
          <Badge tone="warn">{t.visits.noAllergiesRecorded}</Badge>
        )}
      </div>
    </div>
  );
}
