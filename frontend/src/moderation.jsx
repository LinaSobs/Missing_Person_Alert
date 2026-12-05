
import { useEffect, useState } from 'react';
import { Check } from 'lucide-react';
import { getCasePhoto } from './api.js';

// These keys must match RequiredChecklist
// in the backend AdminController.cs.

export const CHECKLIST_ITEMS = [
  {
    key: 'photo',
    label: 'The photograph is recent and clear, and is not a stock, celebrity or copied image.'
  },
  {
    key: 'details',
    label: 'The details are consistent: age, dates, clothing and place.'
  },
  {
    key: 'contact',
    label: "The reporter's contact details look genuine, and I have no conflict of interest."
  },
  {
    key: 'safeguarding',
    label: 'I considered safeguarding: children, domestic abuse, custody disputes and stalking.'
  },
  {
    key: 'duplicate',
    label: 'This is not a duplicate of another report, or of a person who was already found.'
  }
];

// Displays the photograph submitted with the report.

function CasePhotoPreview({ caseId, token }) {
  const [photoUrl, setPhotoUrl] = useState('');
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  useEffect(() => {
    let cancelled = false;
    let objectUrl = '';

    setPhotoUrl('');
    setError('');
    setLoading(true);

    async function loadPhoto() {
      try {
        const photo = await getCasePhoto(caseId, token);

        if (cancelled) return;

        objectUrl = URL.createObjectURL(photo);
        setPhotoUrl(objectUrl);

      } catch (err) {
        if (!cancelled) {
          setError(
            err.message || 'Unable to load the photograph.'
          );
        }
      } finally {
        if (!cancelled) {
          setLoading(false);
        }
      }
    }

    loadPhoto();

    return () => {
      cancelled = true;

      if (objectUrl) {
        URL.revokeObjectURL(objectUrl);
      }
    };
  }, [caseId, token]);

  return (
    <div
      className="approval-photo"
      style={{
        margin: '16px 0',
        padding: '14px',
        border: '1px solid #d5dce5',
        borderRadius: '10px'
      }}
    >
      <h3 style={{ marginTop: 0 }}>
        Photograph of missing person
      </h3>

      {loading && (
        <p>Loading photograph...</p>
      )}

      {error && (
        <p
          role="alert"
          style={{
            color: '#b42318',
            fontSize: '14px'
          }}
        >
          {error}
        </p>
      )}

      {photoUrl && !loading && (
        <img
          src={photoUrl}
          alt="Photograph submitted with the missing-person report"
          style={{
            display: 'block',
            width: '100%',
            maxHeight: '350px',
            objectFit: 'contain',
            marginTop: '12px',
            borderRadius: '8px',
            background: '#f1f3f5'
          }}
        />
      )}
    </div>
  );
}

// Five-point approval checklist.

export function ApprovalChecklist({
  caseId,
  token,
  busy,
  onConfirm,
  onCancel
}) {
  const [checked, setChecked] = useState({});

  const complete = CHECKLIST_ITEMS.every(
    item => checked[item.key] === true
  );

  function handleCheck(key, value) {
    setChecked(previous => ({
      ...previous,
      [key]: value
    }));
  }

  return (
    <div
      className="approval-checklist"
      role="group"
      aria-label="Approval checklist"
    >
      <h3>Before approving, confirm each item</h3>

      {/* Display submitted missing-person photograph */}

      <CasePhotoPreview
        caseId={caseId}
        token={token}
      />

      {/* Five required approval questions */}

      <div className="checklist-items">
        {CHECKLIST_ITEMS.map(item => (
          <label
            key={item.key}
            className="consent-row"
          >
            <input
              type="checkbox"
              checked={Boolean(checked[item.key])}
              onChange={event =>
                handleCheck(
                  item.key,
                  event.target.checked
                )
              }
            />

            <span>{item.label}</span>
          </label>
        ))}
      </div>

      {/* Checklist action buttons */}

      <div className="moderation-actions">

        <button
          type="button"
          className="button button-outline"
          disabled={busy}
          onClick={onCancel}
        >
          Cancel
        </button>

        <button
          type="button"
          className="button button-primary"
          disabled={!complete || busy}
          onClick={() =>
            onConfirm(
              CHECKLIST_ITEMS.map(item => item.key)
            )
          }
        >
          <Check size={16} />

          {busy
            ? 'Approving...'
            : 'Confirm and approve'}
        </button>

      </div>
    </div>
  );
}
