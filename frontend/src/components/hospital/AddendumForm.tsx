"use client";

import { TextAreaField } from "@/components/ui";
import { ActionForm } from "@/components/ui/ActionForm";
import type { Messages } from "@/i18n";
import type { FormState } from "@/lib/api/problem";

export function AddendumForm({ action, t }: { action: (state: FormState, form: FormData) => Promise<FormState>; t: Pick<Messages, "visits"> }) {
  return (
    <ActionForm action={action} submitLabel={t.visits.addAddendum} variant="secondary">
      {(state) => <TextAreaField label={t.visits.addendum} name="text" hint={t.visits.addendumHint} rows={3} errors={state.fieldErrors?.text} />}
    </ActionForm>
  );
}
