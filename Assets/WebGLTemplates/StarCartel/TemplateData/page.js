(function () {
  "use strict";

  var box = document.getElementById("game-box");
  var canvas = document.getElementById("unity-canvas");
  var loading = document.getElementById("loading");
  var notice = document.getElementById("mobile-notice");
  var errorPanel = document.getElementById("error");
  var fill = document.getElementById("progress-fill");
  var progressText = document.getElementById("progress-text");

  // Mobile rule: the device must have touch AND (a mobile user agent, or iPadOS posing as a Mac, or a coarse
  // primary pointer on a screen whose short side is 820 px or less). A desktop with a touch screen has a fine pointer
  // and a desktop user agent, so it is not mobile; a desktop browser emulating a phone is.
  function isMobileBrowser() {
    var nav = navigator;
    var ua = nav.userAgent || "";
    var touchPoints = nav.maxTouchPoints || 0;
    var hasTouch = touchPoints > 0 || "ontouchstart" in window;
    if (!hasTouch) return false;
    var uaMobile = /Android|iPhone|iPad|iPod|Mobile|Windows Phone|webOS|BlackBerry|Opera Mini|IEMobile/i.test(ua) ||
      (nav.platform === "MacIntel" && touchPoints > 1);
    var coarse = !!(window.matchMedia && window.matchMedia("(pointer: coarse)").matches);
    var shortSide = Math.min(screen.width || 0, screen.height || 0);
    return uaMobile || (coarse && shortSide > 0 && shortSide <= 820);
  }

  // Keys the game uses stay in the game while it has focus.
  var GAME_KEYS = { " ": 1, "Spacebar": 1, "ArrowUp": 1, "ArrowDown": 1, "ArrowLeft": 1, "ArrowRight": 1, "Escape": 1, "p": 1, "P": 1 };
  function captureKeys(e) {
    if (document.activeElement === canvas && GAME_KEYS[e.key] && !e.ctrlKey && !e.metaKey && !e.altKey) e.preventDefault();
  }
  window.addEventListener("keydown", captureKeys, true);
  window.addEventListener("keyup", captureKeys, true);
  canvas.addEventListener("mousedown", function () { canvas.focus(); });
  canvas.addEventListener("contextmenu", function (e) { e.preventDefault(); });

  // The game calls this (through its StarCartelThinking.jslib plugin) when an AI Player starts and stops thinking.
  var thinking = document.getElementById("thinking");
  // x and y are where the status text ends and height is its line height, as fractions of the game box from its top left.
  window.starCartelSetThinking = function (on, x, y, height) {
    if (!thinking) return;
    if (on) {
      thinking.style.left = (x * 100) + "%";
      thinking.style.top = (y * 100) + "%";
      thinking.style.setProperty("--size", (height * 100) + "cqh");
    }
    thinking.className = on ? "active" : "";
  };

  function showError(message) {
    loading.hidden = true;
    notice.hidden = true;
    document.getElementById("error-text").textContent = message;
    errorPanel.hidden = false;
  }

  var started = false;
  function start() {
    if (started) return;
    started = true;
    notice.hidden = true;
    loading.hidden = false;

    var script = document.createElement("script");
    script.src = STAR_CARTEL_BUILD.loaderUrl;
    script.onload = function () {
      createUnityInstance(canvas, STAR_CARTEL_BUILD.config, function (progress) {
        var percent = Math.round(progress * 100);
        fill.style.width = percent + "%";
        progressText.textContent = "Loading... " + percent + "%";
      }).then(function () {
        loading.hidden = true;
        box.className = "running";
        canvas.focus();
      }).catch(function (message) {
        showError("Star Cartel could not start: " + message);
      });
    };
    script.onerror = function () { showError("Star Cartel could not be loaded. Please reload the page."); };
    document.body.appendChild(script);
  }

  if (isMobileBrowser()) {
    loading.hidden = true;
    notice.hidden = false;
    document.getElementById("play-anyway").addEventListener("click", function (e) { e.preventDefault(); start(); });
  } else {
    start();
  }
})();
