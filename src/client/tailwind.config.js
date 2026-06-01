/** @type {import('tailwindcss').Config} */
// UX.A.0 — Tailwind consumes design tokens via CSS variables.
// Templates use semantic Tailwind classes (e.g. bg-canvas, text-fg-primary) which
// resolve to var(--bharat-*) tokens defined in src/styles/tokens.css.
module.exports = {
  content: [
    './src/**/*.{html,ts}',
  ],
  theme: {
    extend: {
      colors: {
        canvas:          'var(--bharat-bg-canvas)',
        surface:         'var(--bharat-bg-surface)',
        elevated:        'var(--bharat-bg-elevated)',
        overlay:         'var(--bharat-bg-overlay)',
        'fg-primary':    'var(--bharat-text-primary)',
        'fg-muted':      'var(--bharat-text-muted)',
        'fg-subtle':     'var(--bharat-text-subtle)',
        border:          'var(--bharat-border)',
        'border-strong': 'var(--bharat-border-strong)',
        success:         'var(--bharat-success)',
        warning:         'var(--bharat-warning)',
        danger:          'var(--bharat-danger)',
        info:            'var(--bharat-info)',
        saffron: {
          50:  'var(--bharat-saffron-50)',
          100: 'var(--bharat-saffron-100)',
          200: 'var(--bharat-saffron-200)',
          300: 'var(--bharat-saffron-300)',
          400: 'var(--bharat-saffron-400)',
          500: 'var(--bharat-saffron-500)',
          600: 'var(--bharat-saffron-600)',
          700: 'var(--bharat-saffron-700)',
          800: 'var(--bharat-saffron-800)',
          900: 'var(--bharat-saffron-900)',
        },
      },
      borderRadius: {
        sm:      'var(--bharat-radius-sm)',
        DEFAULT: 'var(--bharat-radius-md)',
        lg:      'var(--bharat-radius-lg)',
        pill:    'var(--bharat-radius-pill)',
      },
      boxShadow: {
        sm: 'var(--bharat-shadow-sm)',
        md: 'var(--bharat-shadow-md)',
        lg: 'var(--bharat-shadow-lg)',
      },
      fontFamily: {
        sans: ['var(--bharat-font-sans)'],
        mono: ['var(--bharat-font-mono)'],
      },
      transitionDuration: {
        fast:    'var(--bharat-motion-fast)',
        DEFAULT: 'var(--bharat-motion-base)',
        slow:    'var(--bharat-motion-slow)',
      },
      transitionTimingFunction: {
        standard: 'var(--bharat-easing-standard)',
        emphasis: 'var(--bharat-easing-emphasis)',
      },
    },
  },
  plugins: [],
};

