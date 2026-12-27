// What the window shows. Everything a design needs to know is here, so that no design invents its own facts.
// Inside the app, native.js puts the facts of this PC in their place.
window.DATA = {
  pc: { memoryGB: 32, screens: [{ name: 'Second screen', note: 'left' }, { name: 'Main screen', note: 'right, main' }], engine: true, engineOwn: true, terminal: true },
  // The wallpapers. Each one brings its own colors. veil = how dark the glass has to be over it, so that white text stays readable on its brightest spot
  walls: {
    forest: { name: 'Forest', accent: '#9dbd94', on: '#10200c', tint: '24 44 15', ground: '#0e160b', veil: 58 },
    city: { name: 'Blue city', accent: '#a0baf4', on: '#0d1a3d', tint: '24 43 98', ground: '#0b1127', veil: 40 },
    grey: { name: 'Grey forest', accent: '#eeeeee', on: '#1c1c1b', tint: '76 74 73', ground: '#161716', veil: 46 },
    saturn: { name: 'Saturn', accent: '#e2cfa6', on: '#241d0f', tint: '20 18 16', ground: '#0d0c0a', veil: 60 },
    workbench: { name: 'Workbench', accent: '#ff9d57', on: '#2b1303', tint: '13 38 43', ground: '#0b1b1f', veil: 40 },
    lean: { name: 'Plain', accent: '#7fc4d6', on: '#08242b', tint: '34 38 41', ground: '#131618', veil: 40 }
  },
  // The picture of the user's own Windows. The app replaces it with the real one.
  own: { name: 'Your own', accent: '#4cc2ff', on: '#14161a', tint: '32 32 34', ground: '#101113', veil: 60, src: 'saturn.jpg' },
  // Whatever Wallpaper Engine shows. The app replaces picture and colors with what is really on the screen.
  engine: { name: 'Animated', accent: '#e2cfa6', on: '#16181b', tint: '36 39 43', ground: '#111315', veil: 62, src: 'saturn.jpg' },
  looks: [
    { id: 'monolith', name: 'Monolith', line: 'Like the Monolith shell on Linux. A glass bar and dock, with colors taken from the picture.',
      variants: [{ id: 'forest', name: 'Forest', wall: 'forest' }, { id: 'city', name: 'Blue city', wall: 'city' }, { id: 'grey', name: 'Grey forest', wall: 'grey' }],
      bar: 'island', dock: 'float', corners: 8, titles: 'none', glass: true, dark: true, motion: 'soft', moving: true, screens: true },
    { id: 'saturn', name: 'Saturn', line: 'Quiet and dark. Two small corners, no dock, a lot of empty space.',
      wall: 'saturn', bar: 'corners', dock: 'none', corners: 8, titles: 'none', glass: true, dark: true, motion: 'soft', moving: true, screens: true },
    { id: 'workbench', name: 'Workbench', line: 'For building things. Straight edges, a full bar, tools on the left, a plain grid behind.',
      wall: 'workbench', bar: 'strip', dock: 'side', corners: 0, titles: 'tinted', glass: false, dark: true, motion: 'quick', moving: false, screens: true },
    { id: 'lean', name: 'Lean', line: 'The fastest one. No blur, no animations, a plain picture, the normal taskbar.',
      wall: 'lean', bar: 'taskbar', dock: 'none', corners: 8, titles: 'dark', glass: false, dark: true, motion: 'off', moving: false, screens: true },
    { id: 'mywindows', name: 'My Windows', line: 'Your desktop as it was before this app. Always here, always complete.',
      wall: 'own', bar: 'taskbar', dock: 'none', corners: 8, titles: 'dark', glass: true, dark: true, motion: 'soft', moving: true, screens: true }
  ],
  // The parts that cost something. memory in MB, cpu in %, card = % of the graphics card's full speed
  parts: {
    bars: { name: 'Bar and dock', does: 'Drawn by this app', memory: 10, cpu: 0.01, card: 0, from: 'measured on 27 December 2026' },
    app: { name: 'This app', does: 'Waits in the background', memory: 6, cpu: 0, card: 0, from: 'measured on 27 December 2026' },
    wallpaper: { name: 'Wallpaper Engine', does: 'Your moving wallpaper', memory: 163, cpu: 0.55, card: 5, from: 'measured on 27 December 2026' },
    windows: { name: 'Windows itself', does: 'Draws every window', memory: 63, cpu: 0.65, card: 0.2, from: 'measured on 27 December 2026' }
  },
  // What can be tuned. "part" says which part of the desktop it belongs to (also the data-part on the preview).
  tunes: [
    { key: 'accent', part: 'colors', icon: 'palette', name: 'Accent color', line: 'Used for buttons, marks and the active app.', type: 'color', options: [['auto', 'From the picture'], ['#9dbd94', 'Moss'], ['#a0baf4', 'Sky'], ['#e2cfa6', 'Sand'], ['#ff9d57', 'Orange'], ['#f08fa8', 'Rose']] },
    { key: 'glass', part: 'colors', icon: 'drop', name: 'Glass', line: 'Bar and dock show a soft copy of the picture. Windows menus are see-through.', type: 'switch' },
    { key: 'dark', part: 'colors', icon: 'moon', name: 'Dark windows', line: 'Menus and programs use dark colors.', type: 'switch' },
    { key: 'bar', part: 'bar', icon: 'bar', name: 'Bar', line: 'Clock, sound, network and what is playing.', type: 'choice', options: [['island', 'Island'], ['strip', 'Full width'], ['corners', 'Two corners'], ['taskbar', 'Windows taskbar']] },
    { key: 'screens', part: 'bar', icon: 'monitor', name: 'On every screen', line: 'Off: only on the main screen.', type: 'switch' },
    { key: 'dock', part: 'dock', icon: 'dock', name: 'Dock', line: 'Your apps, one click away.', type: 'choice', options: [['float', 'Floating'], ['side', 'Left side'], ['none', 'No dock']] },
    { key: 'corners', part: 'windows', icon: 'corner', name: 'Window corners', line: 'How round every window is.', type: 'choice', options: [[0, 'Square'], [4, 'Slightly round'], [8, 'Round']] },
    { key: 'titles', part: 'windows', icon: 'window', name: 'Title bars', line: 'Only the terminal can hide its title bar. Then Win and an arrow moves it.', type: 'choice', options: [['none', 'Hidden in the terminal'], ['tinted', "In the look's color"], ['dark', 'Normal']] },
    { key: 'motion', part: 'motion', icon: 'motion', name: 'Motion', line: 'Soft and quick are for the canvas, the bar and the dock. Windows itself can only switch its movements on or off.', type: 'choice', options: [['soft', 'Soft'], ['quick', 'Quick'], ['off', 'Off']] },
    { key: 'wall', part: 'wallpaper', icon: 'image', name: 'Picture', line: 'Each one brings its own colors.', type: 'picture' },
    { key: 'moving', part: 'wallpaper', icon: 'play', name: 'Moving wallpaper', line: 'Off: it stands still and saves power.', type: 'switch' }
  ],
  words: { bar: { island: 'Island', strip: 'Full width', corners: 'Two corners', taskbar: 'Windows taskbar' }, dock: { float: 'Floating', side: 'Left side', none: 'None' }, corners: { 0: 'Square', 4: 'Slightly round', 8: 'Round' }, titles: { none: 'Hidden', tinted: 'Tinted', dark: 'Normal' }, motion: { soft: 'Soft', quick: 'Quick', off: 'Off' }, glass: { true: 'On', false: 'Off' }, dark: { true: 'Dark', false: 'Light' }, screens: { true: 'Every screen', false: 'Main screen only' }, moving: { true: 'Moving', false: 'Still' } },
  dock: ['files', 'browser', 'maker', 'shapes', 'chat', 'games', 'notes'], open: ['browser', 'shapes'], active: 'shapes'
};
