// Polled WebSocket for the browser player. States match TransportState: 0 connecting, 1 open, 2 closed.
var GatanSocketLibrary = {
  $gatanSockets: { next: 1, open: {}, leaving: false },

  GatanSocketOpen__deps: ["$gatanSockets"],
  GatanSocketOpen: function (urlPointer) {
    var id = gatanSockets.next++;
    var entry = { state: 0, frames: [], socket: null };
    gatanSockets.open[id] = entry;
    if (!gatanSockets.leaving) {
      gatanSockets.leaving = true;
      // A page left behind may be frozen with its connection open, and the match would keep waiting for its player.
      // If the player comes back to the frozen page, the client finds the connection closed and reconnects.
      window.addEventListener("pagehide", function () {
        for (var key in gatanSockets.open) {
          var left = gatanSockets.open[key];
          left.state = 2;
          if (left.socket) left.socket.close();
        }
      });
    }
    try {
      entry.socket = new WebSocket(UTF8ToString(urlPointer));
      entry.socket.onopen = function () { entry.state = 1; };
      entry.socket.onmessage = function (event) { if (typeof event.data === "string") entry.frames.push(event.data); };
      entry.socket.onclose = function () { entry.state = 2; };
      entry.socket.onerror = function () { entry.state = 2; };
    } catch (error) {
      console.error(error);
      entry.state = 2;
    }
    return id;
  },

  GatanSocketState__deps: ["$gatanSockets"],
  GatanSocketState: function (id) {
    var entry = gatanSockets.open[id];
    return entry ? entry.state : 2;
  },

  GatanSocketSend__deps: ["$gatanSockets"],
  GatanSocketSend: function (id, messagePointer) {
    var entry = gatanSockets.open[id];
    if (entry && entry.state === 1) entry.socket.send(UTF8ToString(messagePointer));
  },

  GatanSocketPending__deps: ["$gatanSockets"],
  GatanSocketPending: function (id) {
    var entry = gatanSockets.open[id];
    return entry ? entry.frames.length : 0;
  },

  GatanSocketReceive__deps: ["$gatanSockets"],
  GatanSocketReceive: function (id) {
    var text = gatanSockets.open[id].frames.shift();
    var size = lengthBytesUTF8(text) + 1;
    var pointer = _malloc(size);
    stringToUTF8(text, pointer, size);
    return pointer;
  },

  GatanSocketClose__deps: ["$gatanSockets"],
  GatanSocketClose: function (id) {
    var entry = gatanSockets.open[id];
    delete gatanSockets.open[id];
    if (entry && entry.socket) entry.socket.close();
  }
};

mergeInto(LibraryManager.library, GatanSocketLibrary);
