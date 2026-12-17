import { ApiError } from "../../api/client";
import type { Refusal } from "../../api/types";
import { ruleTitle } from "./ruleMessages";

export function ErrorBox({ error }: { error: unknown }) {
  if (!(error instanceof ApiError)) {
    return <div className="box refusal">{error instanceof Error ? error.message : String(error)}</div>;
  }
  const r = error.status === 409 ? (error.body as Refusal | undefined) : undefined;
  if (!r) return <div className="box refusal">{error.message}</div>;
  return (
    <div className="box refusal" role="alert">
      <strong>{ruleTitle(r.rule)}</strong>
      <div>{r.message}</div>
      {r.conflictsWith?.length > 0 && <div>Clashes with: {r.conflictsWith.join(", ")}</div>}
    </div>
  );
}
