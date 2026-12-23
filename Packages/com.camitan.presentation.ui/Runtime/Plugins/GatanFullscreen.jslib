// Fullscreen for the whole page. The canvas already fills the page, so it follows by itself.
mergeInto(LibraryManager.library, {
  GatanFullscreenAvailable: function () {
    return document.fullscreenEnabled || document.webkitFullscreenEnabled ? 1 : 0;
  },
  GatanFullscreenActive: function () {
    return document.fullscreenElement || document.webkitFullscreenElement ? 1 : 0;
  },
  GatanFullscreenSet: function (fullscreen) {
    var page = document.documentElement;
    var change = fullscreen
      ? (page.requestFullscreen || page.webkitRequestFullscreen).call(page)
      : (document.exitFullscreen || document.webkitExitFullscreen).call(document);
    // The browser refuses without a recent click; the button simply stays as it was.
    if (change && change.catch) change.catch(function (error) { console.warn(error.message); });
  }
});
