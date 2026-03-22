window.nezaappSharedAuth = window.nezaappSharedAuth || (() => {
    let initialized = false;
    let lastActivityUnixMilliseconds = Date.now();

    const markActivity = () => {
        lastActivityUnixMilliseconds = Date.now();
    };

    const ensureActivityTracker = () => {
        if (initialized) {
            return;
        }

        initialized = true;
        ["click", "keydown", "mousemove", "scroll", "touchstart", "visibilitychange"].forEach((eventName) => {
            window.addEventListener(eventName, markActivity, { passive: true });
        });

        markActivity();
    };

    const getStorage = (scope) => scope === "session" ? window.sessionStorage : window.localStorage;

    return {
        ensureActivityTracker,
        getLastActivityUnixMilliseconds: () => lastActivityUnixMilliseconds,
        isDocumentVisible: () => document.visibilityState === "visible",
        getStorageItem: (scope, key) => getStorage(scope).getItem(key),
        setStorageItem: (scope, key, value) => getStorage(scope).setItem(key, value),
        removeStorageItem: (key) => {
            window.localStorage.removeItem(key);
            window.sessionStorage.removeItem(key);
        }
    };
})();
