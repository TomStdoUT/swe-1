import { useCallback, useEffect, useState } from 'react';
import { CategorizedPoll } from './components/CategorizedPoll';
import { MiniFeed } from './components/MiniFeed';
import { FullFeed } from './components/FullFeed';
import { ToastContainer } from './components/ToastContainer';
import { Login } from './pages/Login';
import { PublicProfiles } from './pages/PublicProfiles';
import { FollowingFeed } from './pages/FollowingFeed';
import { DailyRoulette } from './pages/DailyRoulette';
import { TicTacToePage } from './pages/TicTacToePage';
import './App.css';

function getStoredNotifSeenTime() {
  const raw = localStorage.getItem('poll-notif-last-seen');
  const parsed = raw ? Number(raw) : 0;
  return Number.isFinite(parsed) ? parsed : 0;
}

function App() {
  const [username, setUsername] = useState(null);
  const [userId, setUserId] = useState(null);
  const [userPoints, setUserPoints] = useState(0);
  const [userCosmetics, setUserCosmetics] = useState([]);
  const [restoring, setRestoring] = useState(() => Boolean(sessionStorage.getItem('poll-token')));
  const [currentView, setCurrentView] = useState('creator');
  const [refreshTrigger, setRefreshTrigger] = useState(0);
  const [notifications, setNotifications] = useState([]);
  const [lastSeenNotifAt, setLastSeenNotifAt] = useState(() => getStoredNotifSeenTime());
  const [toasts, setToasts] = useState([]);

  const dismissToast = useCallback((id) => {
    setToasts((prev) => prev.filter((item) => item.id !== id));
  }, []);

  const addToast = useCallback((message, type = 'info') => {
    const id = `${Date.now()}-${Math.random().toString(36).slice(2, 8)}`;
    setToasts((prev) => [...prev.slice(-3), { id, message, type }]);
    setTimeout(() => {
      setToasts((prev) => prev.filter((item) => item.id !== id));
    }, 4000);
  }, []);

  useEffect(() => {
    if (!username) return;

    const fetchNotifications = () => {
      fetch('/api/notifications', {
        headers: { Authorization: `Bearer ${sessionStorage.getItem('poll-token')}` },
      })
        .then((res) => res.json())
        .then((data) => {
          if (Array.isArray(data)) setNotifications(data);
        })
        .catch(() => {});
    };

    fetchNotifications();
    const interval = setInterval(fetchNotifications, 10000);
    return () => clearInterval(interval);
  }, [username]);

  useEffect(() => {
    const token = sessionStorage.getItem('poll-token');
    if (!token) {
      return;
    }

    fetch('/api/user', {
      headers: { Authorization: `Bearer ${token}` },
    })
      .then((res) => res.json())
      .then((data) => {
        if (data && data.pointsBalance !== undefined) {
          setUserPoints(data.pointsBalance);
          setUsername(data.username);
          setUserId(data.id);
          setUserCosmetics(data.purchasedCosmetics || []);
        }
      })
      .catch(() => {})
      .finally(() => setRestoring(false));
  }, [refreshTrigger, currentView]);

  const handleLogin = (user) => {
    sessionStorage.setItem('poll-username', user.username);
    setUsername(user.username);
    setUserId(user.id);
    setUserPoints(user.pointsBalance);
    setUserCosmetics(user.purchasedCosmetics || []);
    setCurrentView('feed');
    addToast(`Welcome back, ${user.username}!`, 'success');
  };

  const handleOpenNotifications = () => {
    const now = Date.now();
    setLastSeenNotifAt(now);
    localStorage.setItem('poll-notif-last-seen', String(now));
    setCurrentView('notifications');
  };

  const handleLogout = () => {
    sessionStorage.removeItem('poll-username');
    sessionStorage.removeItem('poll-token');
    setUsername(null);
    setUserId(null);
    setUserPoints(0);
    setUserCosmetics([]);
    setNotifications([]);
    setCurrentView('creator');
    setRefreshTrigger((prev) => prev + 1);
  };

  const unreadCount = currentView === 'notifications'
    ? 0
    : notifications.filter((notif) => new Date(notif.createdAt).getTime() > lastSeenNotifAt).length;

  if (restoring) return null;
  if (!username) {
    return (
      <>
        <Login onLogin={handleLogin} />
        <ToastContainer toasts={toasts} onDismiss={dismissToast} />
      </>
    );
  }

  return (
    <div className="app-shell">
      <header className="app-navbar">
        <div className="app-navbar-inner">
          <button type="button" className="app-brand" onClick={() => setCurrentView('feed')}>
            <span className="app-brand-mark">P</span>
            <span>PulsePoll</span>
          </button>

          <nav className="app-nav" aria-label="Primary navigation">
            <button
              type="button"
              className={`app-nav-btn ${currentView === 'feed' ? 'is-active' : ''}`}
              onClick={() => setCurrentView('feed')}
            >
              Poll Feed
            </button>
            <button
              type="button"
              className={`app-nav-btn ${currentView === 'creator' ? 'is-active' : ''}`}
              onClick={() => setCurrentView('creator')}
            >
              Create Poll
            </button>
            <button
              type="button"
              className={`app-nav-btn ${currentView === 'following' ? 'is-active' : ''}`}
              onClick={() => setCurrentView('following')}
            >
              Following
            </button>
            <button
              type="button"
              className={`app-nav-btn ${currentView === 'roulette' ? 'is-active' : ''}`}
              onClick={() => setCurrentView('roulette')}
            >
              Daily Roulette
            </button>
            <button
              type="button"
              className={`app-nav-btn ${currentView === 'tictactoe' ? 'is-active' : ''}`}
              onClick={() => setCurrentView('tictactoe')}
            >
              Tic-Tac-Toe
            </button>
            <button
              type="button"
              className={`app-nav-btn ${currentView === 'profiles' ? 'is-active' : ''}`}
              onClick={() => setCurrentView('profiles')}
            >
              Leaderboard & Store
            </button>
            <button
              type="button"
              className={`app-nav-btn ${currentView === 'notifications' ? 'is-active' : ''}`}
              onClick={handleOpenNotifications}
            >
              Notifications
              {unreadCount > 0 && <span className="app-nav-badge">{unreadCount}</span>}
            </button>
          </nav>

          <div className="app-user-meta">
            <span className="app-points-pill">{userPoints} pts</span>
            <span
              className="app-username"
              style={{
                color: userCosmetics.includes('gold_name') ? '#d97706' : undefined,
                textShadow: userCosmetics.includes('glow_border') ? '0 0 8px #a855f7' : undefined,
              }}
            >
              {username}
              {userCosmetics.includes('vip_badge') ? ' ★ VIP' : ''}
            </span>
            <button type="button" className="app-logout-btn" onClick={handleLogout}>
              Log out
            </button>
          </div>
        </div>
      </header>

      <main className="app-main">
        {currentView === 'notifications' ? (
          <section className="notifications-page">
            <div className="notifications-header">
              <div>
                <h1>Notifications</h1>
                <p>Automated poll settlement results and point payouts.</p>
              </div>
              <button
                type="button"
                className="app-logout-btn"
                onClick={() => setCurrentView('feed')}
              >
                Back to Feed
              </button>
            </div>
            {notifications.length === 0 ? (
              <p className="poll-empty">No notifications yet. Vote on a poll and check back when it closes.</p>
            ) : (
              <div className="notifications-list">
                {notifications.map((notif) => (
                  <article key={notif.id} className="notification-card">
                    <p>{notif.content}</p>
                    <time dateTime={notif.createdAt}>{new Date(notif.createdAt).toLocaleString()}</time>
                  </article>
                ))}
              </div>
            )}
          </section>
        ) : currentView === 'profiles' ? (
          <PublicProfiles
            onBack={() => setCurrentView('feed')}
            currentUsername={username}
            ownedCosmetics={userCosmetics}
            onNotify={addToast}
            onPurchaseSuccess={(points, cosmetics) => {
              setUserPoints(points);
              setUserCosmetics(cosmetics);
            }}
          />
        ) : currentView === 'following' ? (
          <FollowingFeed onBack={() => setCurrentView('feed')} />
        ) : currentView === 'roulette' ? (
          <DailyRoulette
            onBack={() => setCurrentView('feed')}
            onSpinSuccess={(newBalance) => {
              setUserPoints(newBalance);
              setRefreshTrigger((prev) => prev + 1);
            }}
          />
        ) : currentView === 'tictactoe' ? (
          <TicTacToePage
            onBack={() => setCurrentView('feed')}
            onPointsChange={(newBalance) => {
              setUserPoints(newBalance);
            }}
            onNotify={addToast}
          />
        ) : currentView === 'creator' ? (
          <div className="creator-layout">
            <CategorizedPoll
              onNotify={addToast}
              onPollCreated={() => setRefreshTrigger((previous) => previous + 1)}
            />
            <MiniFeed
              onNavigate={() => setCurrentView('feed')}
              refreshTrigger={refreshTrigger}
              userId={userId}
              onNotify={addToast}
            />
          </div>
        ) : (
          <FullFeed
            onNavigate={() => setCurrentView('creator')}
            onVoteCast={() => setRefreshTrigger((prev) => prev + 1)}
            userId={userId}
            onNotify={addToast}
          />
        )}
      </main>

      <ToastContainer toasts={toasts} onDismiss={dismissToast} />
    </div>
  );
}

export default App;