import { useState, useEffect } from 'react';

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
    <div style={{ marginBottom: '15px' }}>
      <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: '14px', marginBottom: '8px' }}>
        <span>Time left:</span>
        <strong>{timeLeft}</strong>
      </div>
      <div style={{ width: '100%', height: '8px', background: 'var(--code-bg)', borderRadius: '4px', overflow: 'hidden' }}>
        <div style={{ width: `${progress}%`, height: '100%', background: progress === 100 ? '#dc2626' : 'var(--accent)', transition: 'width 1s linear' }}></div>
      </div>
    </div>
  );
}