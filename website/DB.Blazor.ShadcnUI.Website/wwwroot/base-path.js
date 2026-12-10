// GitHub Pages project sites live under /<repository>/ while the docs markup uses root-relative
// URLs ("/docs/components", "/preview/...", "/typeset.css"). When the base href is not "/", rewrite
// those URLs to the base path so client-side navigation and the preview iframes stay in the app.
(function () {
    var baseElement = document.querySelector("base");
    var base = baseElement ? new URL(baseElement.href).pathname : "/";
    if (base === "/") {
        return;
    }

    function fix(value) {
        if (typeof value !== "string" || value.length === 0) {
            return value;
        }

        if (value.charAt(0) !== "/" || value.charAt(1) === "/" || value.startsWith(base)) {
            return value;
        }

        return base + value.slice(1);
    }

    function fixAttribute(element, attribute) {
        if (!element.hasAttribute || !element.hasAttribute(attribute)) {
            return;
        }

        var current = element.getAttribute(attribute);
        var fixed = fix(current);
        if (fixed !== current) {
            element.setAttribute(attribute, fixed);
        }
    }

    function fixTree(root) {
        if (root.nodeType !== 1) {
            return;
        }

        fixAttribute(root, "href");
        fixAttribute(root, "src");
        fixAttribute(root, "action");
        fixAttribute(root, "poster");
        var elements = root.querySelectorAll("[href],[src],[action],[poster]");
        for (var i = 0; i < elements.length; i++) {
            fixAttribute(elements[i], "href");
            fixAttribute(elements[i], "src");
            fixAttribute(elements[i], "action");
            fixAttribute(elements[i], "poster");
        }
    }

    fixTree(document.documentElement);

    new MutationObserver(function (mutations) {
        for (var i = 0; i < mutations.length; i++) {
            var mutation = mutations[i];
            if (mutation.type === "attributes") {
                fixAttribute(mutation.target, mutation.attributeName);
            } else {
                for (var j = 0; j < mutation.addedNodes.length; j++) {
                    fixTree(mutation.addedNodes[j]);
                }
            }
        }
    }).observe(document.documentElement, {
        childList: true,
        subtree: true,
        attributes: true,
        attributeFilter: ["href", "src", "action", "poster"]
    });

    var pushState = history.pushState;
    history.pushState = function (state, title, url) {
        return pushState.call(this, state, title, typeof url === "string" ? fix(url) : url);
    };

    var replaceState = history.replaceState;
    history.replaceState = function (state, title, url) {
        return replaceState.call(this, state, title, typeof url === "string" ? fix(url) : url);
    };

    if (window.fetch) {
        var fetch = window.fetch;
        window.fetch = function (input, init) {
            return fetch.call(this, typeof input === "string" ? fix(input) : input, init);
        };
    }
})();
