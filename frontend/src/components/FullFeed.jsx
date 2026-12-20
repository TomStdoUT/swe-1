import { useCallback, useEffect, useState } from 'react';
import { FullPollCard } from './FullPollCard';
import './PollForms.css';

const CATEGORIES = ['All', 'Sport', 'Technology', 'Politics', 'Fun', 'Other'];

function normalizeTag(value) {
  return (value || '').trim().replace(/^#+/, '').toLowerCase();
}

async function requestPolls(tag = '') {
  const normalized = normalizeTag(tag);
  const url = normalized
    ? `/api/polls?tag=${encodeURIComponent(normalized)}`
    : '/api/polls';

  const response = await fetch(url, {
    headers: {
      Authorization: `Bearer ${sessionStorage.getItem('poll-token')}`,
    },
  });

  if (!response.ok) {
    throw new Error('Failed to load polls.');
  }

  const data = await response.json();
  return Array.isArray(data) ? data : [];
}

export function FullFeed({ onNavigate, onVoteCast, userId, onNotify }) {
  const [polls, setPolls] = useState([]);
  const [availableTags, setAvailableTags] = useState([]);
  const [selectedCategory, setSelectedCategory] = useState('All');
  const [selectedTag, setSelectedTag] = useState('');
  const [statusFilter, setStatusFilter] = useState('all');
  const [sortBy, setSortBy] = useState('newest');
  const [searchQuery, setSearchQuery] = useState('');
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState('');
  const [nowMs, setNowMs] = useState(() => Date.now());

  useEffect(() => {
    const interval = setInterval(() => {
      setNowMs(Date.now());
    }, 5000);
    return () => clearInterval(interval);
  }, []);

  const fetchPolls = useCallback(async (tagToFilter = selectedTag) => {
    try {
      const data = await requestPolls(tagToFilter);
      setPolls(data);
      if (!normalizeTag(tagToFilter)) {
        const uniqueTags = Array.from(
          new Set(
            data.flatMap((p) => (Array.isArray(p.tags) ? p.tags : []))
              .map((t) => t.trim())
              .filter(Boolean)
          )
        ).sort((a, b) => a.localeCompare(b));
        setAvailableTags(uniqueTags);
      }
      setError('');
    } catch {
      setError('Could not load polls. Please try again.');
    } finally {
      setIsLoading(false);
    }
  }, [selectedTag]);

  const handleSelectTag = useCallback((tag) => {
    setIsLoading(true);
    setSelectedTag((prev) => (normalizeTag(prev) === normalizeTag(tag) ? '' : tag));
  }, []);

  const handleClearTag = () => {
    setIsLoading(true);
    setSelectedTag('');
  };

  useEffect(() => {
    let active = true;

    const loadPolls = async () => {
      try {
        const data = await requestPolls(selectedTag);
        if (active) {
          setPolls(data);
          if (!normalizeTag(selectedTag)) {
            const uniqueTags = Array.from(
              new Set(
                data.flatMap((p) => (Array.isArray(p.tags) ? p.tags : []))
                  .map((t) => t.trim())
                  .filter(Boolean)
              )
            ).sort((a, b) => a.localeCompare(b));
            setAvailableTags(uniqueTags);
          }
          setError('');
        }
      } catch {
        if (active) {
          setError('Could not load polls. Please try again.');
        }
      } finally {
        if (active) {
          setIsLoading(false);
        }
      }
    };

    loadPolls();
    return () => {
      active = false;
    };
  }, [selectedTag]);

  const handleVote = async (pollId, optionIndices, bettedPoints) => {
    try {
      const response = await fetch(`/api/polls/${pollId}/vote`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          Authorization: `Bearer ${sessionStorage.getItem('poll-token')}`,
        },
        body: JSON.stringify({ optionIndices, bettedPoints }),
      });

      const data = await response.json().catch(() => ({}));
      if (!response.ok) {
        if (onNotify) onNotify(data.error || 'Failed to cast vote.', 'error');
        return false;
      }

      if (onNotify) {
        const bonusLabel = data.isEarlyBird ? ' Early Bird 1.5x active!' : '';
        onNotify(`Vote locked in!${bonusLabel}`, 'success');
      }

      await fetchPolls();
      if (onVoteCast) onVoteCast();
      return true;
    } catch {
      if (onNotify) onNotify('Error submitting vote.', 'error');
      return false;
    }
  };

  const handleDelete = async (pollId) => {
    try {
      const response = await fetch(`/api/polls/${pollId}`, {
        method: 'DELETE',
        headers: {
          Authorization: `Bearer ${sessionStorage.getItem('poll-token')}`,
        },
      });

      if (response.ok) {
        setPolls((prev) => prev.filter((p) => p.id !== pollId));
        if (onNotify) onNotify('Poll deleted.', 'success');
      } else {
        const data = await response.json().catch(() => ({}));
        if (onNotify) onNotify(data.error || 'Failed to delete poll.', 'error');
      }
    } catch {
      if (onNotify) onNotify('Error deleting poll.', 'error');
    }
  };

  const handleBoosted = () => {
    fetchPolls();
    if (onVoteCast) onVoteCast();
  };

  const normalizedQuery = searchQuery.trim().toLowerCase();
  const filteredPolls = polls.filter((poll) => {
    const matchesCategory = selectedCategory === 'All' || poll.category === selectedCategory;
    if (!matchesCategory) return false;

    const isPollClosed = poll.isResolved || nowMs >= new Date(poll.closingTime).getTime();
    if (statusFilter === 'active' && isPollClosed) return false;
    if (statusFilter === 'closed' && !isPollClosed) return false;

    if (!normalizedQuery) return true;
    const inQuestion = poll.question?.toLowerCase().includes(normalizedQuery);
    const inTags = Array.isArray(poll.tags)
      && poll.tags.some((tag) => tag.toLowerCase().includes(normalizedQuery));
    return inQuestion || inTags;
  });
  const sortedPolls = [...filteredPolls].sort((a, b) => {
    const createdAtDifference = new Date(b.createdAt).getTime() - new Date(a.createdAt).getTime();

    if (sortBy === 'ending-soon') {
      const aClosingTime = new Date(a.closingTime).getTime();
      const bClosingTime = new Date(b.closingTime).getTime();
      const aIsClosed = a.isResolved || aClosingTime <= nowMs;
      const bIsClosed = b.isResolved || bClosingTime <= nowMs;

      if (aIsClosed !== bIsClosed) return aIsClosed ? 1 : -1;
      return aClosingTime - bClosingTime || createdAtDifference;
    }

    if (sortBy === 'most-votes') {
      return (b.totalVotesCount ?? 0) - (a.totalVotesCount ?? 0) || createdAtDifference;
    }

    return createdAtDifference;
  });

  return (
    <section className="poll-feed-container">
      <div className="poll-feed-header">
        <div>
          <h1>Poll Feed</h1>
          <p>Predict the majority choice, stake points, and earn multipliers.</p>
        </div>
        <button type="button" className="poll-btn poll-btn-primary" onClick={onNavigate}>
          + Create Poll
        </button>
      </div>

      <div className="poll-feed-controls">
        <div className="poll-status-tabs" role="tablist" aria-label="Poll status">
          {[
            { key: 'all', label: 'All' },
            { key: 'active', label: 'Active' },
            { key: 'closed', label: 'Closed' },
          ].map((tab) => (
            <button
              key={tab.key}
              type="button"
              role="tab"
              aria-selected={statusFilter === tab.key}
              className={`poll-status-tab ${statusFilter === tab.key ? 'is-active' : ''}`}
              onClick={() => setStatusFilter(tab.key)}
            >
              {tab.label}
            </button>
          ))}
        </div>

        <div className="poll-pill-row">
          {CATEGORIES.map((category) => (
            <button
              key={category}
              type="button"
              className={`poll-pill ${selectedCategory === category ? 'is-active' : ''}`}
              onClick={() => setSelectedCategory(category)}
            >
              {category}
            </button>
          ))}
        </div>

        {availableTags.length > 0 && (
          <div className="poll-pill-row">
            <span style={{ fontSize: '13px', color: 'var(--text)' }}>Tags:</span>
            {availableTags.map((tag) => {
              const isTagActive = normalizeTag(selectedTag) === normalizeTag(tag);
              return (
                <button
                  key={tag}
                  type="button"
                  className={`poll-pill ${isTagActive ? 'is-active' : ''}`}
                  style={{ padding: '4px 10px', fontSize: '12px' }}
                  onClick={() => handleSelectTag(tag)}
                >
                  #{tag}
                </button>
              );
            })}
            {selectedTag && (
              <button
                type="button"
                className="poll-tag-chip"
                onClick={handleClearTag}
              >
                Clear tag &times;
              </button>
            )}
          </div>
        )}

        <label className="poll-feed-sort-label" htmlFor="poll-feed-sort">
          Sort by
          <select
            id="poll-feed-sort"
            className="poll-select"
            value={sortBy}
            onChange={(event) => setSortBy(event.target.value)}
          >
            <option value="newest">Newest</option>
            <option value="ending-soon">Ending soon</option>
            <option value="most-votes">Most votes</option>
          </select>
        </label>

        <input
          type="text"
          className="poll-input"
          placeholder="Search polls by question or tag..."
          value={searchQuery}
          onChange={(e) => setSearchQuery(e.target.value)}
        />
      </div>

      {error && (
        <p className="poll-error" role="alert">
          {error}
        </p>
      )}

      {isLoading ? (
        <p className="poll-empty">Loading polls...</p>
      ) : sortedPolls.length === 0 ? (
        <p className="poll-empty">No polls match your current filter.</p>
      ) : (
        <div className="poll-card-list">
          {sortedPolls.map((poll) => (
            <FullPollCard
              key={poll.id}
              poll={poll}
              onVote={handleVote}
              onDelete={handleDelete}
              onBoosted={handleBoosted}
              userId={userId}
              onPollFinished={fetchPolls}
              onSelectTag={handleSelectTag}
              onNotify={onNotify}
            />
          ))}
        </div>
      )}
    </section>
  );
}
