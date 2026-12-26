// The simulated screen: the desktop the PC has now (it really changes when a look is used), and the app window on top of it.
//   const win = Shell.open({ width: 1200, height: 780 });   win.innerHTML = ...
(() => {
  window.Shell = {
    buttons: () => `<div class="winbtns" aria-hidden="true"><button tabindex="-1">${icon('minimize', 14)}</button><button tabindex="-1">${icon('maximize', 14)}</button><button tabindex="-1">${icon('close', 14)}</button></div>`,
    open({ width = 1200, height = 780 } = {}) {
      document.body.insertAdjacentHTML('beforeend', '<div id="screen"></div><main id="appwin"></main>');
      const win = document.getElementById('appwin'), desk = Shell.desk = Desk.mount(document.getElementById('screen'), App.active(), { windows: false });
      App.on(why => { if (['apply', 'revert', 'undo'].includes(why)) desk.update(App.active()); });
      // The window keeps its real size and is only made smaller when the screen is too small for it.
      const fit = () => { const k = Math.min(1, (innerWidth - 48) / width, (innerHeight - 150) / height); win.style.cssText += `;width:${width}px;height:${height}px;margin:${-height / 2}px 0 0 ${-width / 2}px;transform:scale(${k})`; };
      fit(); addEventListener('resize', fit);
      // number keys and arrows belong to the picker around this page when this page does not use them itself
      addEventListener('keydown', e => { if (!e.defaultPrevented && parent !== window && /^[1-9]$/.test(e.key) && !/INPUT|TEXTAREA|SELECT/.test(e.target.tagName)) parent.postMessage({ picker: e.key }, '*'); });
      return win;
    }
  };
})();
