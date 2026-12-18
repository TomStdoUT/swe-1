import { useState, useEffect } from 'react';
import { TimerAndProgress } from './TimerAndProgress';
import './PollForms.css';

const QUICK_BETS = [0, 10, 25, 50];

export function FullPollCard({ poll, onVote, onDelete, onBoosted, userId, onPollFinished, onSelectTag, onNotify }) {
  const existingVote = poll.votes && poll.votes.length > 0 ? poll.votes[0] : null;
  const [selectedOptions, setSelectedOptions] = useState(
    () => (existingVote ? existingVote.optionIndices : [])
  );
  const [bet, setBet] = useState(() => (existingVote ? existingVote.bettedPoints : 0));
  const [votedLocally, setVotedLocally] = useState(false);
  const [isVoting, setIsVoting] = useState(false);
  const [boostedLocally, setBoostedLocally] = useState(false);
  const [isBoosting, setIsBoosting] = useState(false);
  const [confirmDelete, setConfirmDelete] = useState(false);

  const [showComments, setShowComments] = useState(false);
  const [extraComments, setExtraComments] = useState([]);
  const [commentText, setCommentText] = useState('');
  const [isSubmittingComment, setIsSubmittingComment] = useState(false);

  const [nowMs, setNowMs] = useState(() => Date.now());

  const closingMs = new Date(poll.closingTime).getTime();
  const createdMs = new Date(poll.createdAt).getTime();
  const isClosed = nowMs >= closingMs;

  useEffect(() => {
    if (isClosed) return;

    const interval = setInterval(() => {
      const current = Date.now();
      setNowMs(current);
      if (current >= closingMs) {
        clearInterval(interval);
        if (onPollFinished) {
          onPollFinished();
        }
      }
    }, 1000);

    return () => clearInterval(interval);
  }, [closingMs, isClosed, onPollFinished]);

  const hasVoted = Boolean(existingVote) || votedLocally;
  const displayedOptions = existingVote ? existingVote.optionIndices : selectedOptions;
  const displayedBet = existingVote ? existingVote.bettedPoints : bet;
  const isBoosted = Boolean(poll.isBoosted) || boostedLocally;
  const isLocked = isClosed || hasVoted;

  const totalDurationMs = closingMs - createdMs;
  const isEarlyBirdWindow = !isClosed && totalDurationMs > 0 && ((nowMs - createdMs) / totalDurationMs) <= 0.2;
  const activeMultiplier = poll.isDailyChallenge ? 2.0 : (isEarlyBirdWindow ? 1.5 : 1.0);
  const potentialProfit = Math.floor(displayedBet * activeMultiplier);

  const pollComments = poll.comments || [];
  const comments = [
    ...pollComments,
    ...extraComments.filter(
      (extra) => !pollComments.some(
        (existing) => existing.authorName === extra.authorName
          && existing.content === extra.content
          && existing.createdAt === extra.createdAt
      )
    ),
  ];

  const winningOptions = Array.isArray(poll.winningOptions) ? poll.winningOptions : [];
  const optionVoteCounts = Array.isArray(poll.optionVoteCounts) ? poll.optionVoteCounts : [];
  const totalCountedVotes = optionVoteCounts.reduce((sum, count) => sum + count, 0);

  let isWinner = false;
  if (poll.isResolved && hasVoted) {
    isWinner = displayedOptions.some((idx) => winningOptions.includes(idx));
  }

  const handleBoost = async () => {
    if (isClosed || isBoosted || isBoosting || poll.isDailyChallenge) return;

    setIsBoosting(true);
    try {
      const response = await fetch(`/api/polls/${poll.id}/boost`, {
        method: 'POST',
        headers: {
          Authorization: `Bearer ${sessionStorage.getItem('poll-token')}`,
        },
      });

      const data = await response.json().catch(() => ({}));
      if (!response.ok) {
        if (onNotify) onNotify(data.error || 'Failed to boost poll.', 'error');
        return;
      }

      setBoostedLocally(true);
      if (onNotify) onNotify('Poll boosted to the top of the feed!', 'success');
      if (onBoosted) onBoosted();
    } catch {
      if (onNotify) onNotify('Error boosting poll.', 'error');
    } finally {
      setIsBoosting(false);
    }
  };

  const handleAddComment = async (e) => {
    e.preventDefault();

    if (!commentText.trim()) return;

    setIsSubmittingComment(true);
    try {
      const response = await fetch(`/api/polls/${poll.id}/comments`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          Authorization: `Bearer ${sessionStorage.getItem('poll-token')}`,
        },
        body: JSON.stringify({ content: commentText.trim() }),
      });

      if (!response.ok) {
        const data = await response.json().catch(() => ({}));
        if (onNotify) onNotify(data.error || 'Failed to add comment.', 'error');
        return;
      }

      const newComment = await response.json();
      setExtraComments((prev) => [...prev, newComment]);
      setCommentText('');
      if (onNotify) onNotify('Comment posted.', 'success');
    } catch {
      if (onNotify) onNotify('Error submitting comment.', 'error');
    } finally {
      setIsSubmittingComment(false);
    }
  };

  const selectOption = (index) => {
    if (isLocked) return;
    setSelectedOptions([index]);
  };

  const submitVote = async () => {
    setIsVoting(true);
    const success = await onVote(poll.id, displayedOptions, displayedBet);

    if (success) {
      setVotedLocally(true);
    }

    setIsVoting(false);
  };

  const cardClass = `poll-card-surface ${poll.isDailyChallenge ? 'is-daily' : isBoosted ? 'is-boosted' : ''}`;

  return (
    <article className={cardClass}>
      <div className="poll-card-top">
        <div className="poll-badge-row" style={{ marginBottom: 0 }}>
          <span className="poll-badge poll-badge-category">{poll.category}</span>
          {poll.isDailyChallenge && (
            <span className="poll-badge poll-badge-daily">★ Daily Challenge • 2x Points</span>
          )}
          {isBoosted && (
            <span className="poll-badge poll-badge-boosted">⚡ Boosted</span>
          )}
          {isEarlyBirdWindow && !hasVoted && (
            <span className="poll-badge poll-badge-early">1.5x Early Bird Active</span>
          )}
        </div>

        {poll.creatorId === userId && (
          confirmDelete ? (
            <div className="poll-inline-confirm">
              <button
                type="button"
                className="poll-btn poll-btn-danger poll-btn-sm"
                onClick={() => onDelete(poll.id)}
              >
                Confirm
              </button>
              <button
                type="button"
                className="poll-btn poll-btn-sm"
                onClick={() => setConfirmDelete(false)}
              >
                Cancel
              </button>
            </div>
          ) : (
            <button
              type="button"
              className="poll-btn poll-btn-danger poll-btn-sm"
              onClick={() => setConfirmDelete(true)}
            >
              Delete
            </button>
          )
        )}
      </div>

      <h2 style={{ marginTop: '10px' }}>{poll.question}</h2>

      {Array.isArray(poll.tags) && poll.tags.length > 0 && (
        <div className="poll-pill-row" style={{ marginBottom: '12px' }}>
          {poll.tags.map((tag) => (
            <button
              key={tag}
              type="button"
              className="poll-tag-chip"
              onClick={() => onSelectTag && onSelectTag(tag)}
            >
              #{tag}
            </button>
          ))}
        </div>
      )}

      <TimerAndProgress createdAt={poll.createdAt} closingTime={poll.closingTime} />

      <div className="poll-meta-row">
        <span>Total votes: <strong>{poll.totalVotesCount ?? 0}</strong></span>
        <span>Comments: <strong>{comments.length}</strong></span>
      </div>

      <div className="poll-options-list">
        {poll.options.map((opt, index) => {
          const isSelected = displayedOptions.includes(index);
          const isWinningOption = poll.isResolved && winningOptions.includes(index);
          const optionCount = optionVoteCounts[index] ?? 0;
          const percentage = poll.isResolved && totalCountedVotes > 0
            ? Math.round((optionCount * 100) / totalCountedVotes)
            : 0;

          const itemClass = [
            'poll-option-item',
            isSelected ? 'is-selected' : '',
            isWinningOption ? 'is-winner' : '',
            isLocked ? 'is-locked' : '',
          ].filter(Boolean).join(' ');

          return (
            <label key={index} className={itemClass}>
              <div className="poll-option-row">
                <div className="poll-option-left">
                  <input
                    type="radio"
                    name={`poll-${poll.id}`}
                    checked={isSelected}
                    onChange={() => selectOption(index)}
                    disabled={isLocked}
                  />
                  <span>{opt.text || opt}</span>
                </div>

                <div className="poll-option-stats">
                  {isSelected && hasVoted && (
                    <span className="poll-badge poll-badge-category">Your pick</span>
                  )}
                  {isWinningOption && (
                    <span className="poll-badge poll-badge-winner">Winner</span>
                  )}
                  {poll.isResolved && (
                    <span>{percentage}% ({optionCount})</span>
                  )}
                </div>
              </div>

              {poll.isResolved && (
                <div className="poll-result-bar-track">
                  <div className="poll-result-bar-fill" style={{ width: `${percentage}%` }} />
                </div>
              )}
            </label>
          );
        })}

        {isClosed && !hasVoted && (
          <p className="poll-empty">You did not vote in this poll.</p>
        )}
      </div>

      {!isLocked && (
        <div className="poll-bet-panel">
          <div className="poll-bet-controls">
            <input
              type="number"
              min="0"
              className="poll-input poll-bet-input"
              placeholder="Stake (0)"
              value={displayedBet}
              onChange={(e) => setBet(Math.max(0, parseInt(e.target.value, 10) || 0))}
            />
            <div className="poll-pill-row">
              {QUICK_BETS.map((amount) => (
                <button
                  key={amount}
                  type="button"
                  className={`poll-pill ${displayedBet === amount ? 'is-active' : ''}`}
                  style={{ padding: '5px 10px', fontSize: '12px' }}
                  onClick={() => setBet(amount)}
                >
                  {amount === 0 ? 'Free' : `${amount} pts`}
                </button>
              ))}
            </div>
            <button
              type="button"
              className="poll-btn poll-btn-primary"
              onClick={submitVote}
              disabled={displayedOptions.length === 0 || isVoting}
            >
              {isVoting ? 'Submitting...' : 'Lock In Vote'}
            </button>
            {!isBoosted && !poll.isDailyChallenge && (
              <button
                type="button"
                className="poll-btn poll-btn-boost"
                onClick={handleBoost}
                disabled={isBoosting}
              >
                {isBoosting ? 'Boosting...' : '⚡ Boost (30 pts)'}
              </button>
            )}
          </div>

          {displayedBet > 0 && (
            <div className="poll-payout-preview">
              Potential profit if majority wins: +{potentialProfit} pts ({activeMultiplier}x multiplier)
            </div>
          )}
        </div>
      )}

      {!isClosed && hasVoted && (
        <div className="poll-outcome-banner is-pending">
          Vote accepted{displayedBet > 0 ? ` — ${displayedBet} pts staked` : ''}.
          {!isBoosted && !poll.isDailyChallenge && (
            <span style={{ marginLeft: '12px' }}>
              <button
                type="button"
                className="poll-btn poll-btn-boost poll-btn-sm"
                onClick={handleBoost}
                disabled={isBoosting}
              >
                {isBoosting ? 'Boosting...' : '⚡ Boost (30 pts)'}
              </button>
            </span>
          )}
        </div>
      )}

      {isClosed && !poll.isResolved && hasVoted && (
        <div className="poll-outcome-banner is-pending">
          Voting has ended — resolving payouts shortly...
        </div>
      )}

      {poll.isResolved && hasVoted && (
        <div className={`poll-outcome-banner ${isWinner ? 'is-win' : 'is-loss'}`}>
          {isWinner
            ? `Correct! Your choice won${displayedBet > 0 ? ` +${Math.floor(displayedBet * (poll.isDailyChallenge ? 2.0 : (poll.votes[0]?.isEarlyBird ? 1.5 : 1.0)))} pts` : ''}${poll.votes[0]?.isEarlyBird ? ' (1.5x Early Bird!)' : ''}!`
            : `Incorrect. Your choice missed the majority${displayedBet > 0 ? ` (-${displayedBet} pts)` : ''}.`}
        </div>
      )}

      <div className="poll-comments-section">
        <button
          type="button"
          className="poll-comments-toggle"
          onClick={() => setShowComments(!showComments)}
        >
          {showComments ? 'Hide Discussion' : `Discussion (${comments.length})`}
        </button>

        {showComments && (
          <div>
            <div className="poll-comments-list">
              {comments.length === 0 ? (
                <p className="poll-empty" style={{ fontSize: '13px' }}>No comments yet. Start the discussion!</p>
              ) : (
                comments.map((c, i) => (
                  <div key={c.id || i} className="poll-comment-item">
                    <strong>{c.authorName}: </strong>
                    <span>{c.content}</span>
                  </div>
                ))
              )}
            </div>

            <form onSubmit={handleAddComment} className="poll-comment-form">
              <input
                type="text"
                className="poll-input"
                placeholder="Share your reasoning..."
                value={commentText}
                onChange={(e) => setCommentText(e.target.value)}
                maxLength={500}
              />
              <button
                type="submit"
                className="poll-btn poll-btn-primary poll-btn-sm"
                disabled={isSubmittingComment || !commentText.trim()}
              >
                Post
              </button>
            </form>
          </div>
        )}
      </div>
    </article>
  );
}