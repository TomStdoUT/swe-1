import { useEffect, useState } from 'react';
import './PublicProfiles.css';

const STORE_ITEMS = [
  { key: 'gold_name', name: 'Gold Username', description: 'Highlight your name in gold across the platform.', cost: 20 },
  { key: 'glow_border', name: 'Glowing Name', description: 'Add a purple neon glow to your profile display.', cost: 20 },
  { key: 'vip_badge', name: 'VIP Badge', description: 'Show a ★ VIP tag next to your username.', cost: 20 },
];

export function PublicProfiles({ onBack, currentUsername, ownedCosmetics = [], onPurchaseSuccess, onNotify }) {
  const [profiles, setProfiles] = useState([]);
  const [following, setFollowing] = useState(new Set());
  const [sortBy, setSortBy] = useState('points');
  const [error, setError] = useState('');
  const [updatingUser, setUpdatingUser] = useState('');
  const [buyingKey, setBuyingKey] = useState('');

  useEffect(() => {
    let isActive = true;

    const loadProfiles = async () => {
      try {
        const response = await fetch('/api/users');
        if (!response.ok) {
          throw new Error('Could not load profiles.');
        }

        const data = await response.json();
        if (isActive) {
          setProfiles(data);
          setError('');
        }

        const token = sessionStorage.getItem('poll-token');
        if (token) {
          const followingResponse = await fetch('/api/users/following', {
            headers: { Authorization: `Bearer ${token}` },
          });
          if (followingResponse.ok) {
            const followedProfiles = await followingResponse.json();
            if (isActive) setFollowing(new Set(followedProfiles.map((profile) => profile.id)));
          }
        }
      } catch {
        if (isActive) {
          setError('Could not load profiles. Please try again.');
        }
      }
    };

    loadProfiles();
    const refreshInterval = setInterval(loadProfiles, 5000);

    return () => {
      isActive = false;
      clearInterval(refreshInterval);
    };
  }, []);

  const toggleFollow = async (profile) => {
    const shouldFollow = !following.has(profile.id);
    setUpdatingUser(profile.username);

    try {
      const response = await fetch(`/api/users/${profile.id}/follow`, {
        method: shouldFollow ? 'POST' : 'DELETE',
        headers: { Authorization: `Bearer ${sessionStorage.getItem('poll-token')}` },
      });

      if (!response.ok) {
        throw new Error('Could not update follow status. Please try again.');
      }

      setFollowing((previous) => {
        const updated = new Set(previous);
        if (shouldFollow) updated.add(profile.id);
        else updated.delete(profile.id);
        return updated;
      });
      setProfiles((previous) => previous.map((item) => item.id === profile.id
        ? { ...item, followerCount: item.followerCount + (shouldFollow ? 1 : -1) }
        : item));

      if (onNotify) {
        onNotify(shouldFollow ? `Now following ${profile.username}.` : `Unfollowed ${profile.username}.`, 'success');
      }
    } catch (followError) {
      setError(followError.message);
      if (onNotify) onNotify(followError.message, 'error');
    } finally {
      setUpdatingUser('');
    }
  };

  const buyCosmetic = async (item) => {
    setBuyingKey(item.key);
    try {
      const response = await fetch(`/api/users/buy/${item.key}`, {
        method: 'POST',
        headers: { Authorization: `Bearer ${sessionStorage.getItem('poll-token')}` },
      });
      const data = await response.json().catch(() => ({}));
      if (!response.ok) throw new Error(data.error || 'Failed to buy cosmetic.');

      if (onNotify) onNotify(`Unlocked ${item.name}!`, 'success');

      if (onPurchaseSuccess && data.remainingPoints !== undefined) {
        onPurchaseSuccess(data.remainingPoints, data.purchasedCosmetics);

        setProfiles((prevProfiles) => prevProfiles.map((p) => (
          p.username === currentUsername
            ? { ...p, pointsBalance: data.remainingPoints, purchasedCosmetics: data.purchasedCosmetics }
            : p
        )));
      }
    } catch (e) {
      if (onNotify) onNotify(e.message, 'error');
    } finally {
      setBuyingKey('');
    }
  };

  const sortedProfiles = [...profiles].sort((a, b) => {
    if (sortBy === 'accuracy') {
      const accA = a.accuracyRate ?? -1;
      const accB = b.accuracyRate ?? -1;
      if (accB !== accA) return accB - accA;
      return b.totalResolvedVotes - a.totalResolvedVotes;
    }
    if (sortBy === 'followers') {
      if (b.followerCount !== a.followerCount) return b.followerCount - a.followerCount;
      return b.pointsBalance - a.pointsBalance;
    }
    if (b.pointsBalance !== a.pointsBalance) return b.pointsBalance - a.pointsBalance;
    return a.username.localeCompare(b.username);
  });

  return (
    <main className="profiles-page">
      <div className="profiles-heading">
        <div>
          <h1>Leaderboard & Store</h1>
          <p>Unlock profile cosmetics with your earned points and follow top predictors.</p>
        </div>
        <button type="button" onClick={onBack}>
          Back to Feed
        </button>
      </div>

      <section className="store-grid" aria-label="Cosmetic store">
        {STORE_ITEMS.map((item) => {
          const isOwned = ownedCosmetics.includes(item.key);
          return (
            <article key={item.key} className="store-card">
              <div>
                <h3>{item.name}</h3>
                <p>{item.description}</p>
              </div>
              <button
                type="button"
                className={`store-buy-btn ${isOwned ? 'is-owned' : ''}`}
                disabled={isOwned || buyingKey === item.key}
                onClick={() => buyCosmetic(item)}
              >
                {isOwned
                  ? 'Owned ✓'
                  : buyingKey === item.key
                    ? 'Purchasing…'
                    : `Unlock (${item.cost} pts)`}
              </button>
            </article>
          );
        })}
      </section>

      <div className="leaderboard-toolbar">
        <h2>Leaderboard</h2>
        <div className="sort-pills">
          {[
            { key: 'points', label: 'Top Points' },
            { key: 'accuracy', label: 'Best Accuracy' },
            { key: 'followers', label: 'Most Followed' },
          ].map((option) => (
            <button
              key={option.key}
              type="button"
              className={`sort-pill ${sortBy === option.key ? 'is-active' : ''}`}
              onClick={() => setSortBy(option.key)}
            >
              {option.label}
            </button>
          ))}
        </div>
      </div>

      {error && <p className="profiles-error" role="alert">{error}</p>}
      {!error && sortedProfiles.length === 0 && <p>No profiles yet.</p>}

      <div className="profile-list">
        {sortedProfiles.map((profile, index) => {
          const rank = index + 1;
          const rankClass = rank <= 3 ? `rank-${rank}` : '';
          const isFollowing = following.has(profile.id);
          return (
            <article className="profile-card" key={profile.id}>
              <div className="profile-card-header">
                <h2
                  style={{
                    color: profile.purchasedCosmetics?.includes('gold_name') ? '#d97706' : undefined,
                    textShadow: profile.purchasedCosmetics?.includes('glow_border') ? '0 0 8px #a855f7' : undefined,
                  }}
                >
                  {profile.username}
                  {profile.purchasedCosmetics?.includes('vip_badge') ? ' ★ VIP' : ''}
                </h2>
                <span className={`profile-rank-badge ${rankClass}`}>#{rank}</span>
              </div>
              <dl>
                <div>
                  <dt>Points</dt>
                  <dd>{profile.pointsBalance}</dd>
                </div>
                <div>
                  <dt>Accuracy</dt>
                  <dd>
                    {profile.accuracyRate == null ? '—' : `${profile.accuracyRate}%`}
                  </dd>
                </div>
                <div>
                  <dt>Correct predictions</dt>
                  <dd>
                    {profile.correctPredictions} / {profile.totalResolvedVotes}
                  </dd>
                </div>
                <div>
                  <dt>Followers</dt>
                  <dd>{profile.followerCount}</dd>
                </div>
                <div>
                  <dt>Following</dt>
                  <dd>{profile.followingCount}</dd>
                </div>
              </dl>
              {currentUsername?.toLowerCase() !== profile.username.toLowerCase() && (
                <button
                  className={`profile-follow-button ${isFollowing ? 'is-following' : ''}`}
                  type="button"
                  disabled={updatingUser === profile.username}
                  onClick={() => toggleFollow(profile)}
                >
                  {updatingUser === profile.username
                    ? 'Saving…'
                    : isFollowing ? 'Unfollow' : 'Follow'}
                </button>
              )}
            </article>
          );
        })}
      </div>
    </main>
  );
}