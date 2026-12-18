import { useState, useEffect } from 'react';
import './PollForms.css';

export function TimerAndProgress({ createdAt, closingTime }) {
  const [now, setNow] = useState(() => Date.now());

  useEffect(() => {
    const interval = setInterval(() => {
      setNow(Date.now());
    }, 1000);
    return () => clearInterval(interval);
  }, []);

  const closing = new Date(closingTime).getTime();
  const created = new Date(createdAt).getTime();
  const totalDuration = closing - created;
  const remaining = closing - now;

  let timeLeft;
  let progress;

  if (remaining <= 0) {
    timeLeft = 'Closed';
    progress = 100;
  } else {
    const elapsed = now - created;
    progress = totalDuration > 0 ? Math.min(100, Math.max(0, (elapsed / totalDuration) * 100)) : 0;
    const hours = Math.floor(remaining / (1000 * 60 * 60));
    const minutes = Math.floor((remaining / 1000 / 60) % 60);
    const seconds = Math.floor((remaining / 1000) % 60);
    timeLeft = `${hours}h ${minutes}m ${seconds}s left`;
  }

  return (
    <div className="timer-wrapper">
      <div className="timer-header">
        <span>Time remaining</span>
        <strong>{timeLeft}</strong>
      </div>
      <div className="timer-track">
        <div
          className={`timer-fill ${progress === 100 ? 'is-closed' : ''}`}
          style={{ width: `${progress}%` }}
        />
      </div>
    </div>
  );
}