(function () {
    "use strict";

    var contentEl = document.getElementById("content");
    var hljsLinkEl = document.getElementById("hljs-theme");
    var currentTheme = "light";
    var suppressScrollUntil = 0;
    var mermaidCounter = 0;

    function postMessage(payload) {
        if (window.chrome && window.chrome.webview) {
            window.chrome.webview.postMessage(payload);
        }
    }

    function applyTheme(theme) {
        currentTheme = theme === "dark" ? "dark" : "light";
        document.documentElement.setAttribute("data-theme", currentTheme);
        if (hljsLinkEl) {
            hljsLinkEl.href = currentTheme === "dark"
                ? "vendor/hljs/github-dark.min.css"
                : "vendor/hljs/github.min.css";
        }
        initMermaid();
    }

    function initMermaid() {
        if (!window.mermaid) return;
        try {
            window.mermaid.initialize({
                startOnLoad: false,
                theme: currentTheme === "dark" ? "dark" : "default",
                securityLevel: "strict"
            });
        } catch (_) { }
    }

    function renderEnhancements() {
        // 1. Code syntax highlighting via highlight.js
        if (window.hljs) {
            var codeBlocks = contentEl.querySelectorAll("pre code");
            codeBlocks.forEach(function (block) {
                if (block.parentElement && block.parentElement.classList.contains("mermaid")) {
                    return;
                }
                try {
                    window.hljs.highlightElement(block);
                } catch (_) { }
            });
        }

        // 2. LaTeX math via KaTeX
        if (window.katex) {
            var mathNodes = contentEl.querySelectorAll(".math");
            mathNodes.forEach(function (node) {
                var raw = (node.textContent || "").trim();
                var isDisplay = node.tagName === "DIV" || raw.indexOf("\\[") === 0 || raw.indexOf("$$") === 0;
                if ((raw.indexOf("\\[") === 0 && raw.lastIndexOf("\\]") === raw.length - 2) ||
                    (raw.indexOf("\\(") === 0 && raw.lastIndexOf("\\)") === raw.length - 2) ||
                    (raw.indexOf("$$") === 0 && raw.lastIndexOf("$$") === raw.length - 2)) {
                    raw = raw.slice(2, -2);
                } else if (raw.indexOf("$") === 0 && raw.lastIndexOf("$") === raw.length - 1 && raw.length > 2) {
                    raw = raw.slice(1, -1);
                }
                try {
                    window.katex.render(raw, node, {
                        displayMode: isDisplay,
                        throwOnError: false
                    });
                } catch (_) { }
            });
        }

        // 3. Mermaid diagrams
        if (window.mermaid) {
            var diagrams = contentEl.querySelectorAll(".mermaid");
            if (diagrams.length > 0) {
                diagrams.forEach(function (el) {
                    el.removeAttribute("data-processed");
                    if (!el.id) {
                        el.id = "mmd-" + (++mermaidCounter);
                    }
                });
                try {
                    window.mermaid.run({ nodes: diagrams });
                } catch (_) { }
            }
        }

        // 4. Interactive task list checkboxes
        var checkboxes = contentEl.querySelectorAll('input[type="checkbox"]');
        checkboxes.forEach(function (cb, index) {
            cb.disabled = false;
            cb.setAttribute("data-task-index", String(index));
            cb.addEventListener("change", function () {
                postMessage({ type: "task", index: index });
            });
        });
    }

    function resolveLocalImages(baseUrl) {
        if (!baseUrl) return;
        var imgs = contentEl.querySelectorAll("img");
        imgs.forEach(function (img) {
            var src = img.getAttribute("src");
            if (!src) return;
            if (/^(https?:|data:|blob:|file:)/i.test(src)) return;
            var cleaned = src.replace(/\\/g, "/").replace(/^\.\//, "");
            img.src = baseUrl.replace(/\/?$/, "/") + cleaned;
        });
    }

    function renderContent(msg) {
        var pageDir = msg.resolvedDir === "rtl" ? "rtl" : "ltr";
        document.documentElement.setAttribute("dir", pageDir);
        document.documentElement.setAttribute("lang", pageDir === "rtl" ? "ar" : "en");

        if (msg.modeDir === "rtl" || msg.modeDir === "ltr") {
            contentEl.setAttribute("dir", msg.modeDir);
        } else {
            contentEl.removeAttribute("dir");
        }

        if (msg.theme) {
            applyTheme(msg.theme);
        }

        var prevScroll = window.scrollY;
        contentEl.innerHTML = msg.html || "";
        resolveLocalImages(msg.baseUrl);
        renderEnhancements();
        suppressScrollUntil = Date.now() + 120;
        window.scrollTo(0, prevScroll);
    }

    function scrollToRatio(ratio) {
        var max = Math.max(0, document.documentElement.scrollHeight - window.innerHeight);
        suppressScrollUntil = Date.now() + 150;
        window.scrollTo({ top: max * Math.max(0, Math.min(1, ratio)), behavior: "auto" });
    }

    window.addEventListener("scroll", function () {
        if (Date.now() < suppressScrollUntil) return;
        var max = document.documentElement.scrollHeight - window.innerHeight;
        var ratio = max <= 0 ? 0 : window.scrollY / max;
        postMessage({ type: "scroll", ratio: ratio });
    }, { passive: true });

    document.addEventListener("click", function (ev) {
        var link = ev.target && ev.target.closest ? ev.target.closest("a") : null;
        if (!link) return;
        var href = link.getAttribute("href");
        if (!href) return;

        if (href.charAt(0) === "#") {
            ev.preventDefault();
            var id = decodeURIComponent(href.slice(1));
            var target = document.getElementById(id);
            if (target) {
                target.scrollIntoView({ behavior: "smooth" });
            }
            return;
        }

        ev.preventDefault();
        postMessage({ type: "link", href: href });
    });

    if (window.chrome && window.chrome.webview) {
        window.chrome.webview.addEventListener("message", function (event) {
            var msg = event.data;
            if (!msg || !msg.type) return;
            switch (msg.type) {
                case "render":
                    renderContent(msg);
                    break;
                case "theme":
                    applyTheme(msg.theme);
                    renderEnhancements();
                    break;
                case "scroll":
                    scrollToRatio(msg.ratio || 0);
                    break;
                case "print":
                    window.print();
                    break;
            }
        });
    }

    initMermaid();
    postMessage({ type: "ready" });
})();
