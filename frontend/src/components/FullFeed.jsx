import { useCallback, useEffect, useState } from 'react';
import { FullPollCard } from './FullPollCard';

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

export function FullFeed({ onNavigate, onVoteCast, userId }) {
  const [polls, setPolls] = useState([]);
  const [availableTags, setAvailableTags] = useState([]);
  const [selectedCategory, setSelectedCategory] = useState('All');
  const [selectedTag, setSelectedTag] = useState('');
  const [searchQuery, setSearchQuery] = useState('');
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState('');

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

  const handleSelectTag = (tag) => {
    setIsLoading(true);
    setSelectedTag((prev) => (normalizeTag(prev) === normalizeTag(tag) ? '' : tag));
  };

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
        alert(data.error || 'Failed to cast vote.');
        return false;
      }

      await fetchPolls();
      if (onVoteCast) onVoteCast();
      return true;
    } catch {
      alert('Error submitting vote.');
      return false;
    }
  };

  const handleDelete = async (pollId) => {
    if (!window.confirm('Are you sure you want to delete this poll?')) return;

    try {
      const response = await fetch(`/api/polls/${pollId}`, {
        method: 'DELETE',
        headers: {
          Authorization: `Bearer ${sessionStorage.getItem('poll-token')}`,
        },
      });

      if (response.ok) {
        setPolls((prev) => prev.filter((p) => p.id !== pollId));
      } else {
        const data = await response.json().catch(() => ({}));
        alert(data.error || 'Failed to delete poll.');
      }
    } catch {
      alert('Error deleting poll.');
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

    if (!normalizedQuery) return true;
    const inQuestion = poll.question?.toLowerCase().includes(normalizedQuery);
    const inTags = Array.isArray(poll.tags)
      && poll.tags.some((tag) => tag.toLowerCase().includes(normalizedQuery));
    return inQuestion || inTags;
  });

  return (
    <div style={{ maxWidth: '720px', margin: '0 auto', padding: '24px 20px' }}>
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '20px' }}>
        <h2 style={{ margin: 0 }}>Poll Feed</h2>
        <button
          type="button"
          onClick={onNavigate}
          style={{ padding: '8px 16px', borderRadius: '20px', cursor: 'pointer' }}
        >
          Back to Creator
        </button>
      </div>

      <div style={{ display: 'flex', gap: '8px', flexWrap: 'wrap', marginBottom: '14px' }}>
        {CATEGORIES.map((category) => {
          const isActive = selectedCategory === category;
          return (
            <button
              key={category}
              type="button"
              onClick={() => setSelectedCategory(category)}
              style={{
                padding: '6px 14px',
                borderRadius: '16px',
                border: '1px solid var(--border)',
                background: isActive ? 'var(--accent)' : 'var(--bg)',
                color: isActive ? '#fff' : 'var(--text-h)',
                cursor: 'pointer',
                fontWeight: isActive ? 'bold' : 'normal',
              }}
            >
              {category}
            </button>
          );
        })}
      </div>

      {availableTags.length > 0 && (
        <div style={{ display: 'flex', gap: '6px', flexWrap: 'wrap', alignItems: 'center', marginBottom: '14px' }}>
          <span style={{ fontSize: '13px', color: 'var(--text)' }}>Filter by tag:</span>
          {availableTags.map((tag) => {
            const isTagActive = normalizeTag(selectedTag) === normalizeTag(tag);
            return (
              <button
                key={tag}
                type="button"
                onClick={() => handleSelectTag(tag)}
                style={{
                  padding: '4px 10px',
                  borderRadius: '999px',
                  border: '1px solid var(--border)',
                  background: isTagActive ? 'var(--accent)' : 'var(--bg)',
                  color: isTagActive ? '#fff' : 'var(--text-h)',
                  cursor: 'pointer',
                  fontSize: '12px',
                  fontWeight: isTagActive ? 'bold' : 'normal',
                }}
              >
                #{tag}
              </button>
            );
          })}
          {selectedTag && (
            <button
              type="button"
              onClick={handleClearTag}
              style={{
                padding: '4px 10px',
                borderRadius: '999px',
                border: '1px solid var(--border)',
                background: 'var(--code-bg)',
                color: 'var(--text)',
                cursor: 'pointer',
                fontSize: '12px',
              }}
            >
              Clear tag &times;
            </button>
          )}
        </div>
      )}

      <div style={{ marginBottom: '20px' }}>
        <input
          type="text"
          placeholder="Search polls by question or tag..."
          value={searchQuery}
          onChange={(e) => setSearchQuery(e.target.value)}
          style={{
            width: '100%',
            padding: '10px 12px',
            boxSizing: 'border-box',
            borderRadius: '6px',
            border: '1px solid var(--border)',
          }}
        />
      </div>

      {error && (
        <p style={{ color: '#dc2626', marginBottom: '16px' }} role="alert">
          {error}
        </p>
      )}

      {isLoading ? (
        <p style={{ color: 'var(--text)', fontStyle: 'italic' }}>Loading polls...</p>
      ) : filteredPolls.length === 0 ? (
        <p style={{ color: 'var(--text)', fontStyle: 'italic' }}>No polls match your filter.</p>
      ) : (
        filteredPolls.map((poll) => (
          <FullPollCard
            key={poll.id}
            poll={poll}
            onVote={handleVote}
            onDelete={handleDelete}
            onBoosted={handleBoosted}
            userId={userId}
            onPollFinished={() => fetchPolls(selectedTag)}
            onSelectTag={handleSelectTag}
          />
        ))
      )}
    </div>
  );
}