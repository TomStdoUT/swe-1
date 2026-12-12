import { useState, useEffect } from 'react';
import { TimerAndProgress } from './TimerAndProgress';

export function FullPollCard({ poll, onVote, onDelete, onBoosted, userId, onPollFinished, onSelectTag }) {
  const existingVote = poll.votes && poll.votes.length > 0 ? poll.votes[0] : null;
  const [selectedOptions, setSelectedOptions] = useState(
    () => (existingVote ? existingVote.optionIndices : [])
  );
  const [bet, setBet] = useState(() => (existingVote ? existingVote.bettedPoints : 0));
  const [votedLocally, setVotedLocally] = useState(false);
  const [isVoting, setIsVoting] = useState(false);
  const [boostedLocally, setBoostedLocally] = useState(false);
  const [isBoosting, setIsBoosting] = useState(false);

  const [showComments, setShowComments] = useState(false);
  const [extraComments, setExtraComments] = useState([]);
  const [commentText, setCommentText] = useState('');
  const [isSubmittingComment, setIsSubmittingComment] = useState(false);

  const [isClosed, setIsClosed] = useState(
    () => Date.now() >= new Date(poll.closingTime).getTime()
  );

  const hasVoted = Boolean(existingVote) || votedLocally;
  const displayedOptions = existingVote ? existingVote.optionIndices : selectedOptions;
  const displayedBet = existingVote ? existingVote.bettedPoints : bet;
  const isBoosted = Boolean(poll.isBoosted) || boostedLocally;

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

  const handleBoost = async () => {
    if (isClosed || isBoosted || isBoosting || poll.isDailyChallenge) return;

    setIsBoosting(true);
    try {
      const response = await fetch(`/api/polls/${poll.id}/boost`, {
        method: 'POST',
        headers: {
          'Authorization': `Bearer ${sessionStorage.getItem('poll-token')}`
        },
      });

      const data = await response.json().catch(() => ({}));
      if (!response.ok) {
        alert(data.error || 'Failed to boost poll.');
        return;
      }

      setBoostedLocally(true);
      if (onBoosted) onBoosted();
    } catch {
      alert('Error boosting poll.');
    } finally {
      setIsBoosting(false);
    }
  };

  const handleAddComment = async (e) => {
    e.preventDefault();

    if (!commentText.trim())
      return;

    setIsSubmittingComment(true);

    try {
      const response = await fetch(`/api/polls/${poll.id}/comments`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          'Authorization': `Bearer ${sessionStorage.getItem('poll-token')}`
        },
        body: JSON.stringify({ content: commentText.trim() }),
      });

      if (!response.ok) {
        const data = await response.json();
        alert(data.error || 'Failed to add comment.');
        return;
      }

      const newComment = await response.json();
      setExtraComments((prev) => [...prev, newComment]);
      setCommentText('');
    } catch {
      alert('Error submitting comment.');
    } finally {
      setIsSubmittingComment(false);
    }
  };

  useEffect(() => {
    if (isClosed) return;

    const interval = setInterval(() => {
      if (Date.now() >= new Date(poll.closingTime).getTime()) {
        setIsClosed(true);
        clearInterval(interval);

        if (onPollFinished)
          onPollFinished();
      }
    }, 1000);

    return () => clearInterval(interval);
  }, [poll.closingTime, isClosed, onPollFinished]);

  const isLocked = isClosed || hasVoted;

  let isWinner = false;
  if (poll.isResolved && hasVoted) {
    isWinner = displayedOptions.some((idx) => poll.winningOptions.includes(idx));
  }

  const toggleOption = (index) => {
    if (isLocked) return;
    if (poll.allowMultiple) {
      setSelectedOptions((prev) =>
        prev.includes(index) ? prev.filter((i) => i !== index) : [...prev, index]
      );
    } else {
      setSelectedOptions([index]);
    }
  };

  const submitVote = async () => {
    setIsVoting(true);
    const success = await onVote(poll.id, displayedOptions, displayedBet);

    if (success)
      setVotedLocally(true);

    setIsVoting(false);
  };

  const cardBorder = poll.isDailyChallenge
    ? '2px solid var(--accent)'
    : isBoosted
      ? '2px solid #f59e0b'
      : '1px solid var(--border)';

  return (
    <div style={{ border: cardBorder, borderRadius: '8px', padding: '24px', marginBottom: '24px', background: 'var(--bg)', textAlign: 'left', position: 'relative' }}>
      {poll.creatorId === userId && (
        <button
          onClick={() => onDelete(poll.id)}
          style={{ position: 'absolute', top: '24px', right: '24px', background: '#dc2626', color: '#fff', border: 'none', borderRadius: '4px', padding: '6px 12px', cursor: 'pointer', fontWeight: 'bold' }}
        >
          Delete
        </button>
      )}

      {(poll.isDailyChallenge || isBoosted) && (
        <div style={{ display: 'flex', gap: '8px', flexWrap: 'wrap', marginBottom: '8px' }}>
          {poll.isDailyChallenge && (
            <span style={{ display: 'inline-block', background: 'var(--accent)', color: '#fff', fontSize: '12px', fontWeight: 'bold', padding: '3px 8px', borderRadius: '4px' }}>
              ★ Daily Challenge • 2x Points
            </span>
          )}
          {isBoosted && (
            <span style={{ display: 'inline-block', background: '#f59e0b', color: '#fff', fontSize: '12px', fontWeight: 'bold', padding: '3px 8px', borderRadius: '4px' }}>
              ⚡ Boosted
            </span>
          )}
        </div>
      )}

      <h2 style={{ marginTop: 0, paddingRight: '80px' }}>{poll.question}</h2>
      <p style={{ fontSize: '14px', color: 'var(--text)' }}>Category: {poll.category}</p>
      {Array.isArray(poll.tags) && poll.tags.length > 0 && (
        <div style={{ display: 'flex', gap: '6px', flexWrap: 'wrap', marginBottom: '12px' }}>
          {poll.tags.map((tag) => (
            <button
              key={tag}
              type="button"
              onClick={() => onSelectTag && onSelectTag(tag)}
              style={{
                fontSize: '12px',
                padding: '3px 8px',
                borderRadius: '999px',
                border: '1px solid var(--border)',
                background: 'var(--code-bg)',
                color: 'var(--text-h)',
                cursor: onSelectTag ? 'pointer' : 'default',
              }}
            >
              #{tag}
            </button>
          ))}
        </div>
      )}

      <TimerAndProgress createdAt={poll.createdAt} closingTime={poll.closingTime} />

      <div style={{ fontSize: '13px', color: 'var(--text)', marginBottom: '15px' }}>
        Total votes: <strong>{poll.totalVotesCount ?? 0}</strong>
      </div>

      <div style={{ display: 'flex', flexDirection: 'column', gap: '10px', margin: '20px 0' }}>
        {poll.options.map((opt, index) => {
          if (isLocked && !displayedOptions.includes(index)) return null;

          return (
            <label
              key={index}
              style={{ display: 'flex', alignItems: 'center', gap: '10px', cursor: isLocked ? 'default' : 'pointer' }}
            >
              <input
                type={poll.allowMultiple ? 'checkbox' : 'radio'}
                checked={displayedOptions.includes(index)}
                onChange={() => toggleOption(index)}
                disabled={isLocked}
              />
              {opt.text || opt}
            </label>
          );
        })}
        {isLocked && displayedOptions.length === 0 && (
          <p style={{ color: 'var(--text)', fontStyle: 'italic', margin: 0 }}>You have not voted in this poll.</p>
        )}
      </div>

      <div style={{ display: 'flex', gap: '15px', alignItems: 'center', flexWrap: 'wrap' }}>
        <input
          type="number"
          min="0"
          placeholder="Betted points (0)"
          value={displayedBet}
          onChange={(e) => setBet(Math.max(0, parseInt(e.target.value) || 0))}
          style={{ padding: '8px', width: '150px' }}
          disabled={isLocked}
        />
        <button
          onClick={submitVote}
          disabled={displayedOptions.length === 0 || isLocked || isVoting}
          style={{
            padding: '8px 24px',
            background: (displayedOptions.length === 0 || isLocked) ? 'var(--border)' : 'var(--accent)',
            color: (displayedOptions.length === 0 || isLocked) ? 'var(--text)' : '#fff',
            border: 'none',
            borderRadius: '4px',
            cursor: (displayedOptions.length === 0 || isLocked) ? 'not-allowed' : 'pointer'
          }}
        >
          {hasVoted ? 'Vote accepted' : 'Vote'}
        </button>
        {!isClosed && !isBoosted && !poll.isDailyChallenge && (
          <button
            type="button"
            onClick={handleBoost}
            disabled={isBoosting}
            style={{
              padding: '8px 16px',
              background: '#f59e0b',
              color: '#fff',
              border: 'none',
              borderRadius: '4px',
              fontWeight: 'bold',
              cursor: isBoosting ? 'not-allowed' : 'pointer'
            }}
          >
            {isBoosting ? 'Boosting...' : 'Boost Poll (30 pts)'}
          </button>
        )}
      </div>

      {isClosed && !poll.isResolved && hasVoted && (
        <div style={{ marginTop: '20px', padding: '12px', textAlign: 'center', color: 'var(--text)', fontStyle: 'italic' }}>
          Voting has ended.
        </div>
      )}

      {poll.isResolved && hasVoted && (
        <div style={{
          marginTop: '20px',
          padding: '12px',
          borderRadius: '6px',
          background: isWinner ? '#dcfce7' : '#fee2e2',
          color: isWinner ? '#166534' : '#991b1b',
          fontWeight: 'bold',
          textAlign: 'center',
          border: `1px solid ${isWinner ? '#bbf7d0' : '#fecaca'}`
        }}>
          {isWinner
            ? `Correct! Your answer won. You have won ${Math.floor(displayedBet * (poll.isDailyChallenge ? 2.0 : (poll.votes[0]?.isEarlyBird ? 1.5 : 1.0)))}${poll.votes[0]?.isEarlyBird ? ' (1.5x Early Bird!)' : ''} points!`
            : 'Incorrect. Your choice has lost. You have lost your betted points.'}
        </div>
      )}

      <div style={{ marginTop: '20px', borderTop: '1px solid var(--border)', paddingTop: '12px' }}>
        <button
          onClick={() => setShowComments(!showComments)}
          style={{
            background: 'none',
            border: 'none',
            color: 'var(--accent)',
            cursor: 'pointer',
            padding: 0,
            fontSize: '14px',
            fontWeight: 'bold',
          }}
        >
          {showComments ? 'Hide Comments' : `Comments (${comments.length})`}
        </button>

        {showComments && (
          <div style={{ marginTop: '15px', display: 'flex', flexDirection: 'column', gap: '10px' }}>
            <div style={{ display: 'flex', flexDirection: 'column', gap: '8px', maxHeight: '200px', overflowY: 'auto' }}>
              {comments.length === 0 ? (
                <p style={{ fontSize: '13px', color: 'var(--text)', fontStyle: 'italic' }}>No comments yet. Be the first to comment!</p>
              ) : (
                comments.map((c, i) => (
                  <div key={c.id || i} style={{ background: 'var(--code-bg)', padding: '8px 12px', borderRadius: '6px', fontSize: '14px' }}>
                    <strong>{c.authorName}: </strong>
                    <span>{c.content}</span>
                  </div>
                ))
              )}
            </div>

            <form onSubmit={handleAddComment} style={{ display: 'flex', gap: '8px', marginTop: '5px' }}>
              <input
                type="text"
                placeholder="Write a comment..."
                value={commentText}
                onChange={(e) => setCommentText(e.target.value)}
                style={{ flex: 1, padding: '8px', borderRadius: '4px', border: '1px solid var(--border)' }}
              />
              <button
                type="submit"
                disabled={isSubmittingComment || !commentText.trim()}
                style={{ padding: '8px 16px', background: 'var(--accent)', color: '#fff', border: 'none', borderRadius: '4px', cursor: 'pointer' }}
              >
                Post
              </button>
            </form>
          </div>
        )}
      </div>
    </div>
  );
}