import { useState } from 'react';
import { Check } from 'lucide-react';

// The keys must match RequiredChecklist in AdminController.cs.
export const CHECKLIST_ITEMS = [
  { key: 'photo', label: 'The photograph is recent and clear, and is not a stock, celebrity or copied image.' },
  { key: 'details', label: 'The details are consistent: age, dates, clothing and place.' },
  { key: 'contact', label: 'The reporter’s contact details look genuine, and I have no conflict of interest.' },
  { key: 'safeguarding', label: 'I considered safeguarding: children, domestic abuse, custody disputes and stalking.' },
  { key: 'duplicate', label: 'This is not a duplicate of another report, or of a person who was already found.' }
];

export function ApprovalChecklist({ busy, onConfirm, onCancel }) {
  const [checked, setChecked] = useState({});
  const complete = CHECKLIST_ITEMS.every(item => checked[item.key]);

  return (
    <div className="approval-checklist" role="group" aria-label="Approval checklist">
      <strong>Before approving, confirm each item</strong>
      {CHECKLIST_ITEMS.map(item => (
        <label key={item.key} className="consent-row">
          <input
            type="checkbox"
            checked={Boolean(checked[item.key])}
            onChange={event => setChecked({ ...checked, [item.key]: event.target.checked })}
          />
          <span>{item.label}</span>
        </label>
      ))}
      <div className="moderation-actions">
        <button type="button" className="button button-outline" onClick={onCancel}>Cancel</button>
        <button
          type="button"
          className="button button-primary"
          disabled={!complete || busy}
          onClick={() => onConfirm(CHECKLIST_ITEMS.map(item => item.key))}
        >
          <Check size={16} /> Confirm and approve
        </button>
      </div>
    </div>
  );
}
