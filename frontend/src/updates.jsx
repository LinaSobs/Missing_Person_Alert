import { useCallback, useEffect, useState } from 'react';
import { getPendingUpdateRequests, reviewUpdateRequest } from './api.js';

export const UPDATE_TYPES = [
  { value: 'FoundSafe', label: 'The person has been found safe', short: 'Found safe' },
  { value: 'Located', label: 'I know where the person is (they have not been reached yet)', short: 'Person located' },
  { value: 'FoundDeceased', label: 'The person has been found deceased', short: 'Found deceased' },
  { value: 'NewInformation', label: 'I have new information about the case', short: 'New information' },
  { value: 'CloseReport', label: 'Close my report (made by mistake or no longer needed)', short: 'Close report' }
];

const URGENT = ['FoundSafe', 'Located', 'FoundDeceased'];
const shortLabel = value => UPDATE_TYPES.find(type => type.value === value)?.short || value;

// Shown to the reporter inside "My reports". Nothing changes publicly until a moderator approves it.
export function UpdateRequestForm({ busy, onSubmit, onCancel }) {
  const [requestType, setRequestType] = useState('FoundSafe');
  const [note, setNote] = useState('');
  const [evidenceNote, setEvidenceNote] = useState('');
  const urgent = URGENT.includes(requestType);
  const askWhoConfirmed = requestType === 'FoundSafe' || requestType === 'FoundDeceased';
  const evidenceRequired = requestType === 'FoundDeceased';

  function handleSubmit(event) {
    event.preventDefault();
    onSubmit({ requestType, note: note.trim(), evidenceNote: evidenceNote.trim() });
  }

  return (
    <form className="update-form" onSubmit={handleSubmit}>
      <h4>Update this case</h4>
      {urgent && (
        <p className="update-warning">
          <strong>Call SAPS first</strong> (10111 or your nearest police station) and tell the investigating officer.
          Tholana does not replace the police. A moderator must check this update before anything changes publicly.
        </p>
      )}
      <label className="field">
        <span className="field-label">What do you want to tell us? <b className="required">*</b></span>
        <select value={requestType} onChange={event => setRequestType(event.target.value)}>
          {UPDATE_TYPES.map(type => <option key={type.value} value={type.value}>{type.label}</option>)}
        </select>
      </label>
      <label className="field">
        <span className="field-label">Details <b className="required">*</b></span>
        <textarea required minLength={10} maxLength={1000} rows={4} value={note} onChange={event => setNote(event.target.value)} />
        <small className="field-hint">Do not include a home address or other private details. A moderator will contact you.</small>
      </label>
      {askWhoConfirmed && (
        <label className="field">
          <span className="field-label">Who confirmed this?{evidenceRequired && <b className="required"> *</b>}</span>
          <input
            value={evidenceNote}
            maxLength={500}
            required={evidenceRequired}
            minLength={evidenceRequired ? 10 : undefined}
            onChange={event => setEvidenceNote(event.target.value)}
            placeholder="For example: the SAPS officer’s name and the case number"
          />
        </label>
      )}
      <div className="moderation-actions">
        <button type="button" className="button button-outline" onClick={onCancel}>Cancel</button>
        <button type="submit" className="button button-primary" disabled={busy}>Send update</button>
      </div>
    </form>
  );
}

// Shown to moderators and administrators in the review dashboard.
export function UpdateRequestQueue({ token, currentUserId, onChanged, setError, setSuccess }) {
  const [requests, setRequests] = useState([]);
  const [loaded, setLoaded] = useState(false);
  const [busyId, setBusyId] = useState(null);

  const load = useCallback(async () => {
    try {
      setRequests(await getPendingUpdateRequests(token));
    } catch (e) {
      setError(`Could not load update requests. ${e.message}`);
    } finally {
      setLoaded(true);
    }
  }, [token, setError]);

  useEffect(() => { load(); }, [load]);

  async function approve(request) {
    let evidenceNote = '';
    if (URGENT.includes(request.requestType)) {
      const answer = window.prompt('How did you confirm this? For example: you called the reporter back, or spoke to the SAPS officer (name and case number). At least 10 characters.', '');
      if (answer === null) return;
      evidenceNote = answer.trim();
      if (evidenceNote.length < 10) { setError('Record how this was confirmed (at least 10 characters).'); return; }
    }
    await decide(request, 'approve', { evidenceNote });
  }

  async function reject(request) {
    const reason = window.prompt('Why is this update not approved? The person who sent it will see this (at least 5 characters).', '');
    if (reason === null) return;
    if (reason.trim().length < 5) { setError('Give a short reason (at least 5 characters).'); return; }
    await decide(request, 'reject', { reason: reason.trim() });
  }

  async function decide(request, action, body) {
    setBusyId(request.id); setError(''); setSuccess('');
    try {
      const result = await reviewUpdateRequest(request.id, action, body, token);
      setSuccess(result?.message || 'Done.');
      await load();
      if (onChanged) await onChanged();
    } catch (e) {
      setError(e.message);
    } finally {
      setBusyId(null);
    }
  }

  return (
    <>
      <div className="admin-heading"><div><h2>Update requests</h2><p>Reporters and moderators ask to mark a person found, add information or close a report. Found Deceased needs two different moderators.</p></div></div>
      {!loaded ? null : requests.length === 0 ? <p className="muted">No update requests are waiting.</p> : (
        <div className="moderation-list">
          {requests.map(request => {
            const conflict = request.requestedByUserId === currentUserId || request.caseOwnerUserId === currentUserId;
            const secondApproval = request.status === 'AwaitingSecondApproval';
            const sameFirstReviewer = secondApproval && request.firstReviewerUserId === currentUserId;
            const blocked = conflict || sameFirstReviewer;
            return (
              <article className="moderation-card" key={request.id}>
                <div className="moderation-title">
                  <div><h3>{shortLabel(request.requestType)}: {request.personName}</h3><span>{request.caseReference} · requested by {request.requestedByName}</span></div>
                  <span className="pill pending">{secondApproval ? 'Waiting for a second moderator' : 'Awaiting review'}</span>
                </div>
                <p className="moderation-description">{request.note}</p>
                <div className="moderation-private">
                  <span>Who confirmed it: {request.evidenceNote || 'Not recorded yet'}</span>
                  {blocked && <span>{conflict ? 'You requested this, or you submitted this report, so a different moderator must decide.' : 'You gave the first approval, so a different moderator must give the second.'}</span>}
                </div>
                <div className="moderation-actions">
                  <button className="button button-outline" disabled={busyId === request.id || blocked} onClick={() => reject(request)}>Reject</button>
                  <button className="button button-primary" disabled={busyId === request.id || blocked} onClick={() => approve(request)}>{request.requestType === 'FoundDeceased' && !secondApproval ? 'Give first approval' : 'Approve'}</button>
                </div>
              </article>
            );
          })}
        </div>
      )}
    </>
  );
}
