// Where this page runs. In the app (a WebView2 window, or ?app=1 to try it in a browser) the page is the window itself.
// Opened as a file it is a demo: the window stands on a simulated screen.
// The Windows side fills in window(action): 'minimize', 'maximize' (a second time brings the old size back) and 'close'.
window.Host = {
  app: !!window.chrome?.webview || /[?&]app=1\b/.test(location.search),
  window(action) {}
};
