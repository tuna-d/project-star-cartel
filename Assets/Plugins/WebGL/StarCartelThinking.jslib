mergeInto(LibraryManager.library, {
  // Shows the page's spinner at (x, y) with the given height, all fractions of the canvas from its top left, or hides it, while an AI Player thinks (see WebThinkingSignal.cs). The page defines the hook.
  StarCartel_SetThinking: function (thinking, x, y, height) {
    if (typeof window.starCartelSetThinking === "function") window.starCartelSetThinking(thinking !== 0, x, y, height);
  }
});
