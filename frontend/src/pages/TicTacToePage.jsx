import { useCallback, useEffect, useRef, useState } from "react";
const STATUS = {
  InProgress: 0,
  Won: 1,
  Lost: 2,
  Draw: 3,
};

function getAuthToken() {
  return sessionStorage.getItem("poll-token") || "";
}

async function apiRequest(path, options = {}) {
  const token = getAuthToken();
  const response = await fetch(path, {
    ...options,
    headers: {
      "Content-Type": "application/json",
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

export function TicTacToePage({ onPointsChange }) {
  const [game, setGame] = useState(null);
  const [loading, setLoading] = useState(true);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState("");

  const onPointsChangeRef = useRef(onPointsChange);
  useEffect(() => {
    onPointsChangeRef.current = onPointsChange;
  }, [onPointsChange]);

  const syncBalance = useCallback((payload) => {
    if (
      typeof onPointsChangeRef.current === "function" &&
      typeof payload?.remainingPointsBalance === "number"
    ) {
      onPointsChangeRef.current(payload.remainingPointsBalance);
    }
  }, []);

  useEffect(() => {
    let cancelled = false;

    async function fetchInitialGame() {
      try {
        const active = await apiRequest("/api/tictactoe/active");
        if (cancelled) return;
        setGame(active);
        syncBalance(active);
        setError("");
      } catch (err) {
        if (cancelled) return;
        setError(err.message || "Failed to load game.");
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
    setError("");
    try {
      const created = await apiRequest("/api/tictactoe/start", { method: "POST" });
      setGame(created);
      syncBalance(created);
    } catch (err) {
      setError(err.message || "Could not start game.");
    } finally {
      setSubmitting(false);
    }
  };

  const handleCellClick = async (index) => {
    if (!game || game.status !== STATUS.InProgress || submitting) return;
    if (!game.board || game.board[index] !== ".") return;

    setSubmitting(true);
    setError("");
    try {
      const updated = await apiRequest(`/api/tictactoe/${game.gameId}/move`, {
        method: "POST",
        body: JSON.stringify({ cellIndex: index }),
      });
      setGame(updated);
      syncBalance(updated);
    } catch (err) {
      setError(err.message || "Move failed.");
    } finally {
      setSubmitting(false);
    }
  };

  const cells = (game?.board || ".........").split("").slice(0, 9);
  while (cells.length < 9) cells.push(".");

  const isInProgress = game?.status === STATUS.InProgress;
  const canStartNewGame = !game || !isInProgress;

  const statusText = (() => {
    if (loading) return "Loading...";
    if (!game) return "BET 30 points";
    if (game.status === STATUS.InProgress) return "Bot opened (O) — Your turn (X) — BET 30 points";
    if (game.status === STATUS.Won) return `Won (+${game.payoutPoints} pts)`;
    if (game.status === STATUS.Draw) return `Draw (+${game.payoutPoints} pts)`;
    return "Lost (0 pts)";
  })();

  return (
    <div style={{ maxWidth: "420px", margin: "24px auto", padding: "20px", textAlign: "center" }}>
      <h2 style={{ marginTop: 0 }}>Tic-Tac-Toe</h2>
      <p style={{ margin: "8px 0 14px", fontWeight: 600 }}>{statusText}</p>

      {error && (
        <p style={{ color: "#e11d48", margin: "8px 0 14px", fontSize: "14px" }}>
          {error}
        </p>
      )}

      <div
        style={{
          display: "grid",
          gridTemplateColumns: "repeat(3, 76px)",
          gap: "8px",
          justifyContent: "center",
          margin: "16px auto 20px",
        }}
      >
        {cells.map((cell, idx) => {
          const disabled = loading || submitting || !isInProgress || cell !== ".";
          return (
            <button
              key={idx}
              type="button"
              disabled={disabled}
              onClick={() => handleCellClick(idx)}
              style={{
                width: "76px",
                height: "76px",
                fontSize: "28px",
                fontWeight: "bold",
                cursor: disabled ? "not-allowed" : "pointer",
              }}
            >
              {cell === "." ? "" : cell}
            </button>
          );
        })}
      </div>

      {canStartNewGame && (
        <button
          type="button"
          disabled={loading || submitting}
          onClick={handleStartGame}
          style={{ padding: "10px 18px", fontWeight: 600, cursor: "pointer" }}
        >
          {submitting ? "Starting..." : "Start Game"}
        </button>
      )}
    </div>
  );
}

export default TicTacToePage;