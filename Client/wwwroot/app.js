// Small browser helpers for the Document Recognition UI.
window.docRecog = {
    // The server returns UTC. Dates are shown in the browser's local time as dd/MM/yyyy HH:mm:ss.
    // (.NET WebAssembly can't see the browser's time zone, so the formatting is done here.)
    formatLocal: function (iso) {
        if (!iso) return "";
        const d = new Date(iso);
        if (isNaN(d.getTime())) return "";
        const p = (n) => String(n).padStart(2, "0");
        return p(d.getDate()) + "/" + p(d.getMonth() + 1) + "/" + d.getFullYear() + " " +
               p(d.getHours()) + ":" + p(d.getMinutes()) + ":" + p(d.getSeconds());
    },

    // Opens a URL in a new tab (used for "Open in new tab" on the Document tab).
    openInNewTab: function (url) {
        window.open(url, "_blank", "noopener");
    }
};
