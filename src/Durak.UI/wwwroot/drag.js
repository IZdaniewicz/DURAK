// Pointer motion stays inside the WebView. Only a completed drop crosses into .NET.
export function attach(table, receiver) {
    const scroller = table.querySelector(".hand-scroll");
    let active;
    let suppressClick = false;

    function start(event) {
        const card = event.target.closest("[data-card]");
        if (!event.isPrimary || event.button !== 0 || !card || card.disabled || active) return;

        suppressClick = false;
        card.setPointerCapture(event.pointerId);
        active = {
            card, id: event.pointerId, version: table.dataset.version,
            x: event.clientX, y: event.clientY, scroll: scroller.scrollLeft
        };
    }

    function move(event) {
        const drag = active;
        if (!drag || drag.id !== event.pointerId) return;

        const dx = event.clientX - drag.x;
        const dy = event.clientY - drag.y;
        if (!drag.ghost && !drag.scrolling) {
            if (Math.hypot(dx, dy) < 6) return;
            suppressClick = true;
            drag.scrolling = event.pointerType === "touch" && scroller.scrollWidth > scroller.clientWidth
                && Math.abs(dx) > 1.6 * Math.abs(dy);
            if (!drag.scrolling) lift(drag);
        }
        if (drag.scrolling) {
            scroller.scrollLeft = drag.scroll - dx;
        } else {
            drag.ghost.style.transform = `translate3d(${dx}px,${dy}px,0) scale(1.05)`;
        }
    }

    function lift(drag) {
        const source = drag.card;
        const box = source.getBoundingClientRect();
        const ghost = source.firstElementChild.cloneNode(true);
        ghost.setAttribute("aria-hidden", "true");
        const width = source.offsetWidth;
        const height = source.offsetHeight;
        Object.assign(ghost.style, {
            position: "fixed", zIndex: "50", pointerEvents: "none", willChange: "transform",
            width: width + "px", height: height + "px",
            left: (box.left + (box.width - width) / 2) + "px",
            top: (box.top + (box.height - height) / 2) + "px"
        });
        ghost.style.setProperty("--card", width + "px");
        document.body.append(ghost);
        source.classList.add("in-flight");
        drag.ghost = ghost;
    }

    async function finish(event) {
        if (!active || active.id !== event.pointerId) return;
        const drag = active;
        active = null;
        if (!drag.ghost) return;

        const target = document.elementFromPoint(event.clientX, event.clientY);
        try {
            let accepted = false;
            if (event.type === "pointerup" && target?.closest("[data-table], [data-transfer]") &&
                table.contains(target) && table.dataset.version === drag.version) {
                const pair = target.closest("[data-pair]")?.dataset.pair ?? null;
                accepted = await receiver.invokeMethodAsync("DropAsync", table.dataset.game,
                    drag.version, drag.card.dataset.card, pair);
            }
            if (!accepted && !matchMedia("(prefers-reduced-motion: reduce)").matches) {
                await drag.ghost.animate([{transform: drag.ghost.style.transform}, {transform: "none"}],
                    {duration: 135, easing: "ease-out"}).finished;
            }
        } finally {
            drag.ghost.remove();
            drag.card.classList.remove("in-flight");
        }
    }

    function click(event) {
        if (suppressClick && event.detail && event.target.closest("[data-card]")) {
            event.preventDefault();
            event.stopPropagation();
            suppressClick = false;
        }
    }

    table.addEventListener("pointerdown", start);
    table.addEventListener("pointermove", move);
    table.addEventListener("pointerup", finish);
    table.addEventListener("pointercancel", finish);
    table.addEventListener("lostpointercapture", finish);
    table.addEventListener("click", click, true);
    return {
        dispose() {
            active?.ghost?.remove();
            active = null;
            table.removeEventListener("pointerdown", start);
            table.removeEventListener("pointermove", move);
            table.removeEventListener("pointerup", finish);
            table.removeEventListener("pointercancel", finish);
            table.removeEventListener("lostpointercapture", finish);
            table.removeEventListener("click", click, true);
        }
    };
}
