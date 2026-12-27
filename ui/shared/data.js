// What the window shows. Everything a design needs to know is here, so that no design invents its own facts.
// Numbers: measured on 25 and 27 December 2026, except where "from" says "goal".
window.DATA = {
  pc: { memoryGB: 32, screens: [{ name: 'Second screen', note: 'left' }, { name: 'Main screen', note: 'right, main' }] },
  looks: [
    { id: 'monolith', name: 'Monolith', line: 'The desktop from the video. A glass bar and dock, with colors taken from the picture.',
      variants: [
        { id: 'forest', name: 'Forest', wall: 'forest', accent: '#9dbd94', on: '#10200c', tint: '24 44 15', ground: '#0e160b' },
        { id: 'city', name: 'Blue city', wall: 'city', accent: '#a0baf4', on: '#0d1a3d', tint: '24 43 98', ground: '#0b1127' },
        { id: 'grey', name: 'Grey forest', wall: 'grey', accent: '#eeeeee', on: '#1c1c1b', tint: '76 74 73', ground: '#161716' } ],
      bar: 'island', dock: 'float', corners: 8, titles: 'none', glass: true, motion: 'soft', moving: true },
    { id: 'saturn', name: 'Saturn', line: 'Built from the wallpaper you have now. Two small corners, no dock, a lot of empty space.',
      wall: 'saturn', accent: '#e2cfa6', on: '#241d0f', tint: '20 18 16', ground: '#0d0c0a', bar: 'corners', dock: 'none', corners: 8, titles: 'none', glass: true, motion: 'soft', moving: true },
    { id: 'workbench', name: 'Workbench', line: 'For building things. Straight edges, a full bar, tools on the left, a still picture.',
      wall: 'workbench', accent: '#ff9d57', on: '#2b1303', tint: '13 38 43', ground: '#0b1b1f', bar: 'strip', dock: 'side', corners: 0, titles: 'tinted', glass: false, motion: 'quick', moving: false },
    { id: 'lean', name: 'Lean', line: 'The fastest one. No blur, no animations, a still picture, the normal taskbar.',
      wall: 'lean', accent: '#7fc4d6', on: '#08242b', tint: '34 38 41', ground: '#131618', bar: 'taskbar', dock: 'none', corners: 8, titles: 'dark', glass: false, motion: 'off', moving: false },
    { id: 'mywindows', name: 'My Windows', line: 'Your desktop as it was before this app. Always here, always complete.',
      wall: 'saturn', accent: '#4cc2ff', on: '#00263d', tint: '32 32 34', ground: '#101113', bar: 'taskbar', dock: 'none', corners: 8, titles: 'dark', glass: true, motion: 'soft', moving: true }
  ],
  // The parts that cost something. memory in MB, cpu in %, card = % of the graphics card's full speed
  parts: {
    bars: { name: 'Bar and dock', does: 'Drawn by this app', memory: 10, cpu: 0.01, card: 0, from: 'measured on this PC' },
    app: { name: 'This app', does: 'Waits in the background', memory: 6, cpu: 0, card: 0, from: 'measured on this PC' },
    wallpaper: { name: 'Wallpaper Engine', does: 'Your moving wallpaper', memory: 163, cpu: 0.55, card: 5, from: 'measured on this PC' },
    windows: { name: 'Windows itself', does: 'Draws every window', memory: 63, cpu: 0.65, card: 0.2, from: 'measured on this PC' }
  },
  // What can be tuned. "part" says which part of the desktop it belongs to (also the data-part on the preview).
  tunes: [
    { key: 'accent', part: 'colors', icon: 'palette', name: 'Accent color', line: 'Used for buttons, marks and the active app.', type: 'color', options: [['auto', 'From the picture'], ['#9dbd94', 'Moss'], ['#a0baf4', 'Sky'], ['#e2cfa6', 'Sand'], ['#ff9d57', 'Orange'], ['#f08fa8', 'Rose']] },
    { key: 'glass', part: 'colors', icon: 'drop', name: 'Glass', line: 'Bar and dock show a soft copy of the picture.', type: 'switch' },
    { key: 'bar', part: 'bar', icon: 'bar', name: 'Bar', line: 'Clock, sound, network and what is playing.', type: 'choice', options: [['island', 'Island'], ['strip', 'Full width'], ['corners', 'Two corners'], ['taskbar', 'Windows taskbar']] },
    { key: 'dock', part: 'dock', icon: 'dock', name: 'Dock', line: 'Your apps, one click away.', type: 'choice', options: [['float', 'Floating'], ['side', 'Left side'], ['none', 'No dock']] },
    { key: 'corners', part: 'windows', icon: 'corner', name: 'Window corners', line: 'How round every window is.', type: 'choice', options: [[0, 'Square'], [4, 'Slightly round'], [8, 'Round']] },
    { key: 'titles', part: 'windows', icon: 'window', name: 'Title bars', line: 'Only the terminal can hide its title bar. Other programs keep theirs.', type: 'choice', options: [['none', 'Hidden in the terminal'], ['tinted', "In the look's color"], ['dark', 'Normal']] },
    { key: 'motion', part: 'motion', icon: 'motion', name: 'Motion', line: 'Soft and quick are for the canvas, the bar and the dock. Windows itself can only switch its movements on or off.', type: 'choice', options: [['soft', 'Soft'], ['quick', 'Quick'], ['off', 'Off']] },
    { key: 'moving', part: 'wallpaper', icon: 'image', name: 'Moving wallpaper', line: 'Off shows a still picture and saves the graphics card some work.', type: 'switch' }
  ],
  words: { bar: { island: 'Island', strip: 'Full width', corners: 'Two corners', taskbar: 'Windows taskbar' }, dock: { float: 'Floating', side: 'Left side', none: 'None' }, corners: { 0: 'Square', 4: 'Slightly round', 8: 'Round' }, titles: { none: 'Hidden', tinted: 'Tinted', dark: 'Normal' }, motion: { soft: 'Soft', quick: 'Quick', off: 'Off' }, glass: { true: 'On', false: 'Off' }, moving: { true: 'Moving', false: 'Still' }, wall: { forest: 'Forest', city: 'Blue city', grey: 'Grey forest', saturn: 'Saturn', workbench: 'Workbench', lean: 'Plain' } },
  dock: ['files', 'browser', 'maker', 'shapes', 'chat', 'games', 'notes'], open: ['browser', 'shapes'], active: 'shapes'
};
