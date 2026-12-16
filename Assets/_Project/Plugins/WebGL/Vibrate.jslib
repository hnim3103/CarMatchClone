mergeInto(LibraryManager.library, {
    Vibrate: function (ms) {
        if (typeof navigator !== "undefined" && typeof navigator.vibrate === "function") {
            navigator.vibrate(ms);
        }
    }
});
