import { useState, useEffect } from 'react';
import { TimerAndProgress } from './TimerAndProgress';
import './PollForms.css';

export function MiniFeed({ onNavigate, refreshTrigger, userId, onNotify }) {
  const [polls, setPolls] = useState([]);
  const [confirmDeleteId, setConfirmDeleteId] = useState(null);

  useEffect(() => {
    let active = true;

    const loadPolls = async () => {
      try {
        const res = await fetch('/api/polls', {
          headers: { Authorization: `Bearer ${sessionStorage.getItem('poll-token')}` },
        });
        if (!res.ok) return;
        const data = await res.json();
        if (active && Array.isArray(data)) {
          setPolls(data);
        }
      } catch {
        if (active && onNotify) {
          onNotify('Could not refresh recent polls.', 'error');
        }
      }
    };

    loadPolls();
    return () => {
      active = false;
    };
  }, [refreshTrigger, onNotify]);

  const handleDelete = async (pollId) => {
    try {
      const response = await fetch(`/api/polls/${pollId}`, {
        method: 'DELETE',
        headers: { Authorization: `Bearer ${sessionStorage.getItem('poll-token')}` },
      });

      if (response.ok) {
        setPolls((prev) => prev.filter((p) => p.id !== pollId));
        setConfirmDeleteId(null);
        if (onNotify) onNotify('Poll deleted.', 'success');
      } else {
        const data = await response.json().catch(() => ({}));
        if (onNotify) onNotify(data.error || 'Failed to delete poll.', 'error');
      }
    } catch {
      if (onNotify) onNotify('Error deleting poll.', 'error');
    }
  };

  return (
    <section>
      <div className="poll-feed-header" style={{ marginBottom: '14px' }}>
        <h2 style={{ margin: 0 }}>Live Polls</h2>
        <button type="button" className="poll-btn poll-btn-sm" onClick={onNavigate}>
          Open Full Feed
        </button>
      </div>

      {polls.length === 0 ? (
        <p className="poll-empty">No polls yet. Publish the first one!</p>
      ) : (
        <div className="mini-feed-list">
          {polls.map((poll) => (
            <article
              key={poll.id}
              className={`mini-feed-card ${poll.isDailyChallenge ? 'is-daily' : poll.isBoosted ? 'is-boosted' : ''}`}
            >
              <div className="poll-card-top">
                <div className="poll-badge-row" style={{ marginBottom: 0 }}>
                  <span className="poll-badge poll-badge-category">{poll.category}</span>
                  {poll.isDailyChallenge && (
                    <span className="poll-badge poll-badge-daily">★ Daily 2x</span>
                  )}
                  {poll.isBoosted && (
                    <span className="poll-badge poll-badge-boosted">⚡ Boosted</span>
                  )}
                </div>
                {poll.creatorId === userId && (
                  confirmDeleteId === poll.id ? (
                    <div className="poll-inline-confirm">
                      <button
                        type="button"
                        className="poll-btn poll-btn-danger poll-btn-sm"
                        onClick={() => handleDelete(poll.id)}
                      >
                        Confirm
                      </button>
                      <button
                        type="button"
                        className="poll-btn poll-btn-sm"
                        onClick={() => setConfirmDeleteId(null)}
                      >
                        Cancel
                      </button>
                    </div>
                  ) : (
                    <button
                      type="button"
                      className="poll-btn poll-btn-danger poll-btn-sm"
                      onClick={() => setConfirmDeleteId(poll.id)}
                    >
                      Delete
                    </button>
                  )
                )}
              </div>

              <h3 style={{ margin: '10px 0 10px', fontSize: '17px' }}>{poll.question}</h3>
              <TimerAndProgress createdAt={poll.createdAt} closingTime={poll.closingTime} />
              <div className="poll-meta-row" style={{ marginBottom: 0 }}>
                <span>Votes: <strong>{poll.totalVotesCount ?? 0}</strong></span>
                <span>Comments: <strong>{poll.comments?.length ?? 0}</strong></span>
              </div>
            </article>
          ))}
        </div>
      )}
    </section>
  );
}