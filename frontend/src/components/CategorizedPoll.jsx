import { useState } from 'react';
import './PollForms.css';

const CATEGORIES = ['Sport', 'Technology', 'Politics', 'Fun', 'Other'];

const DURATION_PRESETS = [
  { label: '1m', hours: 0, mins: 1, secs: 0 },
  { label: '5m', hours: 0, mins: 5, secs: 0 },
  { label: '1h', hours: 1, mins: 0, secs: 0 },
  { label: '24h', hours: 24, mins: 0, secs: 0 },
];

export function CategorizedPoll({ onPollCreated, onNotify }) {
  const [question, setQuestion] = useState('');
  const [category, setCategory] = useState(CATEGORIES[0]);
  const [tagInput, setTagInput] = useState('');
  const [tags, setTags] = useState([]);
  const [options, setOptions] = useState(['', '']);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [durHours, setDurHours] = useState(0);
  const [durMins, setDurMins] = useState(5);
  const [durSecs, setDurSecs] = useState(0);

  const notify = (message, type = 'info') => {
    if (onNotify) onNotify(message, type);
  };

  const applyPreset = (preset) => {
    setDurHours(preset.hours);
    setDurMins(preset.mins);
    setDurSecs(preset.secs);
  };

  const handleAddTag = () => {
    const cleaned = tagInput.trim().replace(/^#+/, '');
    if (cleaned && !tags.includes(cleaned)) {
      setTags([...tags, cleaned]);
      setTagInput('');
    }
  };

  const handleRemoveTag = (tagToRemove) => {
    setTags(tags.filter((tag) => tag !== tagToRemove));
  };

  const handleSubmit = async (e) => {
    e.preventDefault();

    const totalSeconds = (durHours * 3600) + (durMins * 60) + durSecs;
    if (totalSeconds < 60) {
      notify('The poll must be at least 1 minute (60 seconds) long.', 'error');
      return;
    }

    const finalTags = [...tags];
    const pendingTag = tagInput.trim().replace(/^#+/, '');
    if (pendingTag && !finalTags.includes(pendingTag)) {
      finalTags.push(pendingTag);
      setTagInput('');
    }

    const pollData = {
      question: question.trim(),
      category,
      tags: finalTags,
      options: options.map((opt) => opt.trim()),
      durationSeconds: totalSeconds,
    };

    setIsSubmitting(true);
    try {
      const response = await fetch('/api/polls', {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          Authorization: `Bearer ${sessionStorage.getItem('poll-token')}`,
        },
        body: JSON.stringify(pollData),
      });

      const data = await response.json().catch(() => ({}));

      if (!response.ok) {
        const errorMessage = data.error || (data.errors && Object.values(data.errors).flat().join(', ')) || 'Could not create poll.';
        notify(errorMessage, 'error');
        return;
      }

      notify('Poll published to the feed!', 'success');

      if (onPollCreated) onPollCreated();

      setQuestion('');
      setOptions(['', '']);
      setTags([]);
      setDurHours(0);
      setDurMins(5);
      setDurSecs(0);
    } catch {
      notify('Could not connect to backend server.', 'error');
    } finally {
      setIsSubmitting(false);
    }
  };

  return (
    <form onSubmit={handleSubmit} className="poll-card-surface">
      <h2 className="poll-form-title">Create a Poll</h2>
      <p className="poll-form-subtitle">Ask a single-choice question, set a timer, and let the community predict the majority.</p>

      <div className="poll-field">
        <label htmlFor="poll-question" className="poll-label">Question</label>
        <input
          id="poll-question"
          type="text"
          className="poll-input"
          placeholder="e.g. Which frontend framework will dominate in 2027?"
          value={question}
          onChange={(e) => setQuestion(e.target.value)}
          maxLength={200}
          required
        />
      </div>

      <div className="poll-field">
        <label className="poll-label">Choices (2–6)</label>
        {options.map((opt, index) => (
          <div key={index} className="poll-choice-row">
            <input
              type="text"
              className="poll-input"
              value={opt}
              onChange={(e) => {
                const newOpts = [...options];
                newOpts[index] = e.target.value;
                setOptions(newOpts);
              }}
              required
              maxLength={200}
              placeholder={`Choice ${index + 1}`}
            />
            {options.length > 2 && (
              <button
                type="button"
                className="poll-btn poll-btn-sm"
                onClick={() => setOptions(options.filter((_, i) => i !== index))}
                aria-label={`Remove choice ${index + 1}`}
              >
                &times;
              </button>
            )}
          </div>
        ))}

        {options.length < 6 && (
          <div style={{ marginTop: '10px' }}>
            <button
              type="button"
              className="poll-btn poll-btn-sm"
              onClick={() => setOptions([...options, ''])}
            >
              + Add choice
            </button>
          </div>
        )}
      </div>

      <div className="poll-field">
        <label htmlFor="poll-category" className="poll-label">Category</label>
        <select
          id="poll-category"
          className="poll-select"
          value={category}
          onChange={(e) => setCategory(e.target.value)}
        >
          {CATEGORIES.map((cat) => (
            <option key={cat} value={cat}>{cat}</option>
          ))}
        </select>
      </div>

      <div className="poll-field">
        <label htmlFor="poll-tags" className="poll-label">Tags</label>
        <div className="poll-choice-row" style={{ marginTop: 0 }}>
          <input
            id="poll-tags"
            type="text"
            className="poll-input"
            value={tagInput}
            onChange={(e) => setTagInput(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'Enter') {
                e.preventDefault();
                handleAddTag();
              }
            }}
            placeholder="Add a tag and press Enter"
          />
          <button type="button" className="poll-btn poll-btn-sm" onClick={handleAddTag}>
            Add
          </button>
        </div>
        {tags.length > 0 && (
          <div className="poll-pill-row" style={{ marginTop: '10px' }}>
            {tags.map((tag) => (
              <button
                key={tag}
                type="button"
                className="poll-tag-chip"
                onClick={() => handleRemoveTag(tag)}
              >
                #{tag} &times;
              </button>
            ))}
          </div>
        )}
      </div>

      <div className="poll-field">
        <label className="poll-label">Poll Duration</label>
        <div className="poll-pill-row">
          {DURATION_PRESETS.map((preset) => {
            const isSelected = durHours === preset.hours && durMins === preset.mins && durSecs === preset.secs;
            return (
              <button
                key={preset.label}
                type="button"
                className={`poll-pill ${isSelected ? 'is-active' : ''}`}
                onClick={() => applyPreset(preset)}
              >
                {preset.label}
              </button>
            );
          })}
        </div>
        <div className="poll-duration-grid">
          <div className="poll-duration-cell">
            <input
              type="number"
              min="0"
              className="poll-input"
              value={durHours}
              onChange={(e) => setDurHours(Math.max(0, parseInt(e.target.value, 10) || 0))}
            />
            <span>Hours</span>
          </div>
          <div className="poll-duration-cell">
            <input
              type="number"
              min="0"
              max="59"
              className="poll-input"
              value={durMins}
              onChange={(e) => setDurMins(Math.max(0, Math.min(59, parseInt(e.target.value, 10) || 0)))}
            />
            <span>Minutes</span>
          </div>
          <div className="poll-duration-cell">
            <input
              type="number"
              min="0"
              max="59"
              className="poll-input"
              value={durSecs}
              onChange={(e) => setDurSecs(Math.max(0, Math.min(59, parseInt(e.target.value, 10) || 0)))}
            />
            <span>Seconds</span>
          </div>
        </div>
      </div>

      <button type="submit" className="poll-btn poll-btn-primary" style={{ width: '100%' }} disabled={isSubmitting}>
        {isSubmitting ? 'Publishing...' : 'Publish Poll'}
      </button>
    </form>
  );
}