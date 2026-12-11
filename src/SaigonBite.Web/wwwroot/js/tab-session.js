// Per-tab login support (see Infrastructure/TabScopedCookieManager.cs).
// Each tab keeps its own id in sessionStorage and publishes it as the "sb_tab" cookie,
// so the server knows which tab's login to use for the request that is about to be sent.
(function () {
    var KEY = "sb_tab_id";
    var COOKIE = "sb_tab";

    function newId() {
        var a = new Uint8Array(12);
        (window.crypto || window.msCrypto).getRandomValues(a);
        return Array.prototype.map.call(a, function (b) { return (b % 36).toString(36); }).join("");
    }

    var id;
    try {
        id = sessionStorage.getItem(KEY);
        if (!id) { id = newId(); sessionStorage.setItem(KEY, id); }
    } catch (e) { return; } // storage blocked: fall back to the shared login cookie

    function current() {
        var m = document.cookie.match(new RegExp("(?:^|; )" + COOKIE + "=([^;]*)"));
        return m ? m[1] : null;
    }
    function publish() {
        if (current() !== id) document.cookie = COOKIE + "=" + id + "; path=/; SameSite=Lax";
    }

    // First load in this tab: if another tab's id was in the cookie, the server just rendered
    // the wrong user's page, so claim the cookie and reload once.
    var wasStale = current() !== id;
    publish();
    if (wasStale && current() === id) {
        var FLAG = "sb_tab_reloaded";
        if (!sessionStorage.getItem(FLAG)) {
            sessionStorage.setItem(FLAG, "1");
            location.reload();
            return;
        }
    }
    try { sessionStorage.removeItem("sb_tab_reloaded"); } catch (e) { }

    // Another tab may have overwritten the cookie while this one sat in the background.
    window.addEventListener("focus", publish);
    window.addEventListener("pageshow", publish);
    document.addEventListener("visibilitychange", function () { if (!document.hidden) publish(); });
    document.addEventListener("click", publish, true);
    document.addEventListener("submit", publish, true);
})();
