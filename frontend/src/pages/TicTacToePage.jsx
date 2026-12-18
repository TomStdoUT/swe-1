import { useCallback, useEffect, useRef, useState } from 'react';
import './TicTacToePage.css';

const STATUS = {
  InProgress: 0,
  Won: 1,
  Lost: 2,
  Draw: 3,
};

function getAuthToken() {
  return sessionStorage.getItem('poll-token') || '';
}

async function apiRequest(path, options = {}) {
  const token = getAuthToken();
  const response = await fetch(path, {
    ...options,
    headers: {
      'Content-Type': 'application/json',
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
      ...(options.headers || {}),
    },
  });

  const text = await response.text();
  let data = null;
  if (text) {
    try {
      data = JSON.parse(text);
    } catch {
      data = null;
    }
  }

  if (!response.ok) {
    throw new Error(data?.error || data?.message || `Request failed (${response.status})`);
  }

  return data;
}

export function TicTacToePage({ onBack, onPointsChange, onNotify }) {
  const [game, setGame] = useState(null);
  const [loading, setLoading] = useState(true);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState('');

  const onPointsChangeRef = useRef(onPointsChange);
  useEffect(() => {
    onPointsChangeRef.current = onPointsChange;
  }, [onPointsChange]);

  const syncBalance = useCallback((payload) => {
    if (
      typeof onPointsChangeRef.current === 'function'
      && typeof payload?.remainingPointsBalance === 'number'
    ) {
      onPointsChangeRef.current(payload.remainingPointsBalance);
    }
  }, []);

  useEffect(() => {
    let cancelled = false;

    async function fetchInitialGame() {
      try {
        const active = await apiRequest('/api/tictactoe/active');
        if (cancelled) return;
        setGame(active);
        syncBalance(active);
        setError('');
      } catch (err) {
        if (cancelled) return;
        setError(err.message || 'Failed to load game.');
      } finally {
        if (!cancelled) setLoading(false);
      }
    }

    fetchInitialGame();

    return () => {
      cancelled = true;
    };
  }, [syncBalance]);

  const handleStartGame = async () => {
    setSubmitting(true);
    setError('');
    try {
      const created = await apiRequest('/api/tictactoe/start', { method: 'POST' });
      setGame(created);
      syncBalance(created);
    } catch (err) {
      const msg = err.message || 'Could not start game.';
      setError(msg);
      if (onNotify) onNotify(msg, 'error');
    } finally {
      setSubmitting(false);
    }
  };

  const handleCellClick = async (index) => {
    if (!game || game.status !== STATUS.InProgress || submitting) return;
    if (!game.board || game.board[index] !== '.') return;

    setSubmitting(true);
    setError('');
    try {
      const updated = await apiRequest(`/api/tictactoe/${game.gameId}/move`, {
        method: 'POST',
        body: JSON.stringify({ cellIndex: index }),
      });
      setGame(updated);
      syncBalance(updated);
      if (onNotify) {
        if (updated.status === STATUS.Won) onNotify(`You won +${updated.payoutPoints} pts!`, 'success');
        else if (updated.status === STATUS.Draw) onNotify(`Draw — ${updated.payoutPoints} pts refunded.`, 'info');
      }
    } catch (err) {
      const msg = err.message || 'Move failed.';
      setError(msg);
      if (onNotify) onNotify(msg, 'error');
    } finally {
      setSubmitting(false);
    }
  };

  const cells = (game?.board || '.........').split('').slice(0, 9);
  while (cells.length < 9) cells.push('.');

  const isInProgress = game?.status === STATUS.InProgress;
  const canStartNewGame = !game || !isInProgress;

  let statusText = 'Ready to play';
  let statusClass = 'ttt-status';

  if (loading) {
    statusText = 'Loading game...';
  } else if (!game) {
    statusText = 'Stake 30 points to challenge the bot.';
  } else if (game.status === STATUS.InProgress) {
    statusText = 'Bot opened (O) — Your turn (X)';
  } else if (game.status === STATUS.Won) {
    statusText = `Victory! You won +${game.payoutPoints} pts`;
    statusClass = 'ttt-status is-won';
  } else if (game.status === STATUS.Draw) {
    statusText = `Draw — ${game.payoutPoints} pts returned`;
    statusClass = 'ttt-status is-draw';
  } else {
    statusText = 'Bot won — better luck next round';
    statusClass = 'ttt-status is-lost';
  }

  return (
    <main className="ttt-page">
      <div className="ttt-header">
        <div>
          <h1>Tic-Tac-Toe</h1>
          <p>Challenge the bot with your points balance.</p>
        </div>
        <button type="button" onClick={onBack}>Back to Feed</button>
      </div>

      <section className="ttt-stage">
        <span className="ttt-rules-pill">Bet 30 pts • Win 60 pts • Draw 30 pts</span>

        <div className={statusClass}>{statusText}</div>

        {error && <p className="ttt-error" role="alert">{error}</p>}

        <div className="ttt-board">
          {cells.map((cell, idx) => {
            const disabled = loading || submitting || !isInProgress || cell !== '.';
            const cellClass = `ttt-cell ${cell === 'X' ? 'is-x' : cell === 'O' ? 'is-o' : ''}`;
            return (
              <button
                key={idx}
                type="button"
                className={cellClass}
                disabled={disabled}
                onClick={() => handleCellClick(idx)}
              >
                {cell === '.' ? '' : cell}
              </button>
            );
          })}
        </div>

        {canStartNewGame && (
          <button
            type="button"
            className="ttt-start-btn"
            disabled={loading || submitting}
            onClick={handleStartGame}
          >
            {submitting ? 'Starting…' : game ? 'Play Again (30 pts)' : 'Start Game (30 pts)'}
          </button>
        )}
      </section>
    </main>
  );
}