// UX.A.3 — Locked navigation tree.
// Source of truth for the left-rail nav. Order is locked; do not reshuffle without
// a tracker entry referencing this file.

export interface NavItem {
  id: string;
  label: string;
  icon?: string;        // material-symbols name (theme-aware)
  route?: string;       // absolute route path; absent for group headers
  children?: NavItem[]; // depth ≤ 2 enforced by shell layout
  badge?: 'live' | 'beta' | 'soon';
}

export const NAV_TREE: NavItem[] = [
  { id: 'dashboard', label: 'Dashboard',  icon: 'dashboard',     route: '/' },
  { id: 'jobs',      label: 'Jobs',        icon: 'work',          route: '/jobs' },
  { id: 'cinema-os', label: 'Cinema OS',   icon: 'movie_filter',  route: '/cinema-os', badge: 'beta' },
  {
    id: 'lab', label: 'Lab', icon: 'science',
    children: [
      { id: 'lab-assets', label: 'Asset Library', route: '/lab/assets' },
      { id: 'lab-editor', label: 'Scene Editor',  route: '/lab/editor' },
      { id: 'lab-vlab',   label: 'Video Lab',     route: '/lab/vlab', badge: 'soon' },
    ],
  },
  {
    id: 'studio', label: 'Studio', icon: 'movie_creation',
    children: [
      { id: 'studio-render',   label: 'Render Modes',       route: '/studio/render',   badge: 'beta' },
      { id: 'studio-ai',       label: 'Asset Intelligence', route: '/studio/ai',       badge: 'soon' },
      { id: 'studio-channels', label: 'Channels',           route: '/studio/channels', badge: 'soon' },
    ],
  },
  { id: 'review',    label: 'Review',     icon: 'rate_review',  route: '/review' },
  { id: 'analytics', label: 'Insights',   icon: 'insights',     route: '/analytics' },
  { id: 'settings',  label: 'Settings',   icon: 'settings',     route: '/settings', badge: 'soon' },
];
