mergeInto(LibraryManager.library, {
  // Shows or hides the page's spinner while an AI Player thinks (see WebThinkingSignal.cs). The page defines the hook.
  StarCartel_SetThinking: function (thinking) {
    if (typeof window.starCartelSetThinking === "function") window.starCartelSetThinking(thinking !== 0);
  }
});
