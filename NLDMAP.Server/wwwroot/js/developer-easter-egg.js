const sequence = "esoyam";
const maxKeyGap = 2000;
const soundtrack = "https://audio-ssl.itunes.apple.com/itunes-assets/AudioPreview221/v4/8d/3e/00/8d3e00ac-e1c2-30b6-d806-6af32458a094/mzaf_7293057771505229197.plus.aac.p.m4a";

class DeveloperEasterEgg extends HTMLElement {
    #position = 0;
    #lastKeyTime = 0;
    #player;

    connectedCallback() {
        document.addEventListener("keydown", this.#handleKey);
    }

    disconnectedCallback() {
        document.removeEventListener("keydown", this.#handleKey);
        this.#position = 0;
        this.#stopMusic();
    }

    #stopMusic = () => {
        if (!this.#player) return;
        this.#player.pause();
        this.#player.removeAttribute("src");
        this.#player.load();
        this.#player = null;
    };

    #startMusic(dialog) {
        const player = dialog.querySelector("[data-egg-player]");
        if (!player) return;

        this.#stopMusic();
        player.src = soundtrack;
        this.#player = player;
        dialog.addEventListener("close", this.#stopMusic, { once: true });
        // Keep the controls available if the browser requires a separate play click.
        void player.play().catch(() => {});
    }

    #handleKey = event => {
        const dialog = this.querySelector("dialog");
        const target = event.target;
        const typing = target instanceof HTMLElement &&
            (target.isContentEditable || target.closest("input, textarea, select, [role=textbox]"));

        if (!dialog || dialog.open || typing || event.isComposing || event.defaultPrevented ||
            event.ctrlKey || event.altKey || event.metaKey) {
            this.#position = 0;
            return;
        }
        if (event.repeat) return;

        if (event.timeStamp - this.#lastKeyTime > maxKeyGap) this.#position = 0;
        this.#lastKeyTime = event.timeStamp;
        const key = event.key.toLowerCase();
        this.#position = key === sequence[this.#position]
            ? this.#position + 1
            : Number(key === sequence[0]);

        if (this.#position === sequence.length) {
            this.#position = 0;
            dialog.showModal();
            this.#startMusic(dialog);
        }
    };
}

customElements.define("nldmap-developer-egg", DeveloperEasterEgg);
