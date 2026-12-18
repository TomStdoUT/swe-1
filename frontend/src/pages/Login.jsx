import { useState } from 'react';
import './Login.css';

export function Login({ onLogin }) {
  const [isRegistering, setIsRegistering] = useState(false);
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState('');
  const [isSubmitting, setIsSubmitting] = useState(false);

  async function handleSubmit(event) {
    event.preventDefault();
    setError('');
    setIsSubmitting(true);

    const endpoint = isRegistering ? '/api/register' : '/api/login';

    try {
      const response = await fetch(endpoint, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ username, password }),
      });

      const result = await response.json().catch(() => ({}));

      if (!response.ok) {
        setError(result.error || `The server returned ${response.status}.`);
        return;
      }

      sessionStorage.setItem('poll-token', result.token);
      onLogin(result.profile);
    } catch {
      setError('Could not reach the app server.');
    } finally {
      setIsSubmitting(false);
    }
  }

  return (
    <main className="login-page">
      <form className="login-card" onSubmit={handleSubmit}>
        <div className="login-brand">
          <span className="login-brand-mark">P</span>
          <span>PulsePoll</span>
        </div>
        <h1>{isRegistering ? 'Create an account' : 'Sign in'}</h1>
        <p className="login-description">
          {isRegistering
            ? 'Start with 100 points and predict community polls.'
            : 'Predict majority votes, stake points, and climb the leaderboard.'}
        </p>

        <label htmlFor="username">Username</label>
        <input
          id="username"
          autoComplete="username"
          maxLength={40}
          placeholder="e.g. Tom"
          value={username}
          onChange={(event) => setUsername(event.target.value)}
          required
        />

        <label htmlFor="password">Password</label>
        <input
          id="password"
          type="password"
          autoComplete={isRegistering ? 'new-password' : 'current-password'}
          placeholder={isRegistering ? 'At least 6 characters' : 'Enter your password'}
          value={password}
          onChange={(event) => setPassword(event.target.value)}
          required
        />

        {error && <p className="login-error" role="alert">{error}</p>}

        <button type="submit" className="login-submit-btn" disabled={isSubmitting}>
          {isSubmitting
            ? (isRegistering ? 'Creating account…' : 'Signing in…')
            : (isRegistering ? 'Register' : 'Continue')}
        </button>

        <p className="login-switch">
          {isRegistering ? 'Already have an account? ' : 'Need an account? '}
          <button
            type="button"
            className="login-switch-btn"
            onClick={() => {
              setIsRegistering(!isRegistering);
              setError('');
            }}
          >
            {isRegistering ? 'Sign in' : 'Register'}
          </button>
        </p>
      </form>
    </main>
  );
}