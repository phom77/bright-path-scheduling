import type { ImportIssue } from "../../api/types";

export function IssuesPanel({ issues }: { issues: ImportIssue[] }) {
  const blocking = issues.filter((i) => !i.loaded);
  const warnings = issues.filter((i) => i.loaded);
  if (issues.length === 0) return null;
  return (
    <section className="panel">
      <h2>Needs a decision</h2>
      {blocking.length === 0 && <p className="muted">Nothing is blocked.</p>}
      <ul className="blocking">
        {blocking.map((i, k) => (
          <li key={k}>
            <strong>{i.rowId}</strong> <span className="badge red">not loaded</span> {i.detail}
            <span className="muted"> ({i.rule}) — a person must choose</span>
          </li>
        ))}
      </ul>
      {warnings.length > 0 && (
        <details>
          <summary>{warnings.length} warnings (loaded anyway)</summary>
          <ul>
            {warnings.map((i, k) => (
              <li key={k}><strong>{i.rowId}</strong> {i.detail} <span className="muted">({i.rule})</span></li>
            ))}
          </ul>
        </details>
      )}
    </section>
  );
}
