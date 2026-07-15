window.speech = {
    recognition: null,
    isRecording: false,
    lipSyncTimer: null,
    lipSyncDelayTimer: null,
    lipSyncTokenTimer: null,
    activeWordState: null,
    isTextLipSyncActive: false,
    hasSpeechBoundary: false,
    currentTtsRate: 1,
    voicesReadyPromise: null,
    preferredFemaleVoiceNames: [
        "jenny",
        "aria",
        "sonia",
        "libby",
        "ava",
        "emma",
        "clara",
        "samantha",
        "karen",
        "victoria",
        "zira",
        "susan",
        "tessa"
    ],
    preferredNaturalVoiceTerms: [
        "natural",
        "online",
        "neural",
        "premium",
        "enhanced"
    ],
    avoidedMaleVoiceNames: [
        "david",
        "mark",
        "guy",
        "george",
        "daniel",
        "ryan",
        "james",
        "thomas"
    ],

    normalizeVoiceText: function (value) {
        return (value || "").toString().toLowerCase();
    },

    loadVoices: function () {
        if (!window.speechSynthesis) {
            return Promise.resolve([]);
        }

        const currentVoices = window.speechSynthesis.getVoices();
        if (currentVoices && currentVoices.length > 0) {
            return Promise.resolve(currentVoices);
        }

        if (this.voicesReadyPromise) {
            return this.voicesReadyPromise;
        }

        this.voicesReadyPromise = new Promise((resolve) => {
            const finish = () => {
                const voices = window.speechSynthesis.getVoices() || [];
                if (voices.length > 0) {
                    resolve(voices);
                    return true;
                }

                return false;
            };

            if (finish()) {
                return;
            }

            const previousHandler = window.speechSynthesis.onvoiceschanged;
            const timeoutId = window.setTimeout(() => {
                resolve(window.speechSynthesis.getVoices() || []);
            }, 1200);

            window.speechSynthesis.onvoiceschanged = (event) => {
                if (typeof previousHandler === "function") {
                    previousHandler.call(window.speechSynthesis, event);
                }

                const voices = window.speechSynthesis.getVoices() || [];
                if (voices.length > 0) {
                    window.clearTimeout(timeoutId);
                    resolve(voices);
                }
            };
        });

        return this.voicesReadyPromise;
    },

    scoreVoice: function (voice, requestedLang) {
        const voiceName = this.normalizeVoiceText(voice.name);
        const voiceLang = this.normalizeVoiceText(voice.lang);
        const requested = this.normalizeVoiceText(requestedLang || "en-US");
        const requestedBase = requested.split("-")[0];
        let score = 0;

        if (voiceLang === requested) {
            score += 80;
        } else if (voiceLang.startsWith(`${requestedBase}-`)) {
            score += 55;
        } else if (voiceLang.startsWith("en")) {
            score += 25;
        }

        this.preferredFemaleVoiceNames.forEach((name, index) => {
            if (voiceName.includes(name)) {
                score += 160 - index;
            }
        });

        this.preferredNaturalVoiceTerms.forEach((term) => {
            if (voiceName.includes(term)) {
                score += 35;
            }
        });

        this.avoidedMaleVoiceNames.forEach((name) => {
            if (voiceName.includes(name)) {
                score -= 220;
            }
        });

        if (voice.localService === false) {
            score += 12;
        }

        return score;
    },

    getPreferredTtsVoice: async function (lang) {
        const voices = await this.loadVoices();
        if (!voices || voices.length === 0) {
            return null;
        }

        return voices
            .filter((voice) => this.normalizeVoiceText(voice.lang).startsWith("en"))
            .sort((a, b) => this.scoreVoice(b, lang) - this.scoreVoice(a, lang))[0] || null;
    },

    createSilenceCue: function () {
        return {
            mouthOpen: 0,
            viseme: "sil",
            emphasis: 0
        };
    },

    digitWordMap: {
        "0": "zero",
        "1": "one",
        "2": "two",
        "3": "three",
        "4": "four",
        "5": "five",
        "6": "six",
        "7": "seven",
        "8": "eight",
        "9": "nine"
    },

    letterWordMap: {
        a: "ay",
        b: "bee",
        c: "see",
        d: "dee",
        e: "ee",
        f: "eff",
        g: "gee",
        h: "aitch",
        i: "eye",
        j: "jay",
        k: "kay",
        l: "ell",
        m: "em",
        n: "en",
        o: "oh",
        p: "pee",
        q: "cue",
        r: "ar",
        s: "ess",
        t: "tee",
        u: "you",
        v: "vee",
        w: "double you",
        x: "ex",
        y: "why",
        z: "zed"
    },

    getLipSyncTokenRegex: function () {
        return /(?:RM|USD)\s*\d+(?:[.,/-]\d+)*|[A-Za-z]+[A-Za-z0-9]*(?:[-/'][A-Za-z0-9]+)*|\d+(?:[.,/-]\d+)*/g;
    },

    expandNumberForLipSync: function (value) {
        const token = (value || "").toString();
        if (!/\d/.test(token)) {
            return token;
        }

        const spokenParts = [];
        for (const char of token) {
            if (this.digitWordMap[char]) {
                spokenParts.push(this.digitWordMap[char]);
            } else if (/[a-z]/i.test(char)) {
                const lowerChar = char.toLowerCase();
                spokenParts.push(this.letterWordMap[lowerChar] || lowerChar);
            } else if (char === ".") {
                spokenParts.push("point");
            } else if (char === ",") {
                spokenParts.push("point");
            } else if (char === "-") {
                spokenParts.push("dash");
            } else if (char === "/") {
                spokenParts.push("slash");
            }
        }

        return spokenParts.join(" ");
    },

    normalizeLipSyncWord: function (word) {
        return this.expandNumberForLipSync(word)
            .toLowerCase()
            .replace(/rm\s*/g, "ringgit ")
            .replace(/usd\s*/g, "dollar ")
            .replace(/[^a-z'\s]/g, " ")
            .replace(/\s+/g, " ")
            .trim();
    },

    buildCueFromChunk: function (chunk) {
        const text = (chunk || "").toLowerCase();
        if (!text.trim()) {
            return this.createSilenceCue();
        }

        let viseme = "DD";
        let emphasis = 0.45;

        if (/(th)/.test(text)) {
            viseme = "TH";
            emphasis = 0.62;
        } else if (/(sh|ch|j|zh)/.test(text)) {
            viseme = "CH";
            emphasis = 0.72;
        } else if (/(f|v)/.test(text)) {
            viseme = "FF";
            emphasis = 0.48;
        } else if (/(s|z|x)/.test(text)) {
            viseme = "SS";
            emphasis = 0.46;
        } else if (/(m|b|p)/.test(text)) {
            viseme = "PP";
            emphasis = 0.26;
        } else if (/(k|g|c|q)/.test(text)) {
            viseme = "kk";
            emphasis = 0.56;
        } else if (/(oo|ou|u|w)/.test(text)) {
            viseme = "U";
            emphasis = 0.52;
        } else if (/(ow|oa|o|aw)/.test(text)) {
            viseme = "O";
            emphasis = 0.58;
        } else if (/(ee|ea|e)/.test(text)) {
            viseme = "E";
            emphasis = 0.44;
        } else if (/(ii|i|y)/.test(text)) {
            viseme = "I";
            emphasis = 0.42;
        } else if (/(a|ai|ei)/.test(text)) {
            viseme = "aa";
            emphasis = 0.68;
        }

        const vowelCount = (text.match(/[aeiouy]/g) || []).length;
        const mouthOpen = Math.min(1, 0.18 + (vowelCount * 0.15) + emphasis * 0.35);

        return {
            mouthOpen,
            viseme,
            emphasis
        };
    },

    buildWordPlan: function (word) {
        const cleanWord = this.normalizeLipSyncWord(word);

        if (!cleanWord) {
            return [this.createSilenceCue()];
        }

        const chunks = cleanWord.match(/th|sh|ch|ee|oo|ou|ow|ai|ei|ea|[a-z]/g) || [cleanWord];
        const plan = chunks.map((chunk) => this.buildCueFromChunk(chunk));
        plan.push(this.createSilenceCue());
        return plan;
    },

    findWordAtIndex: function (text, charIndex) {
        const source = text || "";
        const matches = [...source.matchAll(this.getLipSyncTokenRegex())];
        for (const match of matches) {
            const start = match.index || 0;
            const end = start + match[0].length;
            if (charIndex >= start && charIndex < end) {
                return match[0];
            }
        }

        return matches.length > 0 ? matches[matches.length - 1][0] : "";
    },

    tokenizeLipSyncText: function (text) {
        return (text || "")
            .match(this.getLipSyncTokenRegex()) || [];
    },

    pushSpeechCue: function (cue) {
        if (window.avatarAssistant && typeof window.avatarAssistant.setSpeechCue === "function") {
            window.avatarAssistant.setSpeechCue(cue || this.createSilenceCue());
            return;
        }

        if (window.avatarAssistant && window.avatarAssistant.onSpeechProgress) {
            window.avatarAssistant.onSpeechProgress((cue && cue.mouthOpen) || 0);
        }
    },

    clearLipSyncTimer: function () {
        if (this.lipSyncDelayTimer) {
            clearTimeout(this.lipSyncDelayTimer);
            this.lipSyncDelayTimer = null;
        }

        if (this.lipSyncTimer) {
            clearInterval(this.lipSyncTimer);
            this.lipSyncTimer = null;
        }
    },

    clearTextLipSync: function () {
        if (this.lipSyncTokenTimer) {
            clearTimeout(this.lipSyncTokenTimer);
            this.lipSyncTokenTimer = null;
        }

        this.isTextLipSyncActive = false;
    },

    clearAllLipSync: function () {
        this.clearTextLipSync();
        this.clearLipSyncTimer();
        this.activeWordState = null;
        this.pushSpeechCue(this.createSilenceCue());
    },

    estimateWordDuration: function (word, rate) {
        const cleanWord = this.normalizeLipSyncWord(word).replace(/[^a-z]/gi, "");
        const length = Math.max(cleanWord.length, 1);
        const punctuationBoost = /[,.!?;:]$/.test(word || "") ? 85 : 0;
        const duration = (120 + (length * 42) + punctuationBoost) / Math.max(rate || 1, 0.65);
        return Math.max(85, Math.min(460, Math.round(duration)));
    },

    startWordLipSync: function (word, rate) {
        const plan = this.buildWordPlan(word);
        const durationMs = this.estimateWordDuration(word, rate);
        const stepMs = Math.max(48, Math.min(120, Math.round(durationMs / Math.max(plan.length, 1))));

        this.clearLipSyncTimer();
        this.activeWordState = {
            plan,
            index: 0,
            durationMs,
            stepMs
        };

        this.pushSpeechCue(plan[0]);

        if (plan.length <= 1) {
            return;
        }

        this.lipSyncTimer = window.setInterval(() => {
            if (!this.activeWordState || !this.activeWordState.plan.length) {
                this.clearLipSyncTimer();
                this.pushSpeechCue(this.createSilenceCue());
                return;
            }

            const nextIndex = this.activeWordState.index + 1;
            if (nextIndex >= this.activeWordState.plan.length) {
                this.clearLipSyncTimer();
                this.activeWordState = null;
                this.pushSpeechCue(this.createSilenceCue());
                return;
            }

            this.activeWordState.index = nextIndex;
            this.pushSpeechCue(this.activeWordState.plan[nextIndex]);
        }, stepMs);
    },

    scheduleWordLipSync: function (word, rate, delayMs) {
        if (this.lipSyncDelayTimer) {
            clearTimeout(this.lipSyncDelayTimer);
            this.lipSyncDelayTimer = null;
        }

        this.lipSyncDelayTimer = window.setTimeout(() => {
            this.lipSyncDelayTimer = null;
            this.startWordLipSync(word, rate);
        }, Math.max(delayMs || 0, 0));
    },

    startTextLipSync: function (text, rate, startDelayMs) {
        const tokens = this.tokenizeLipSyncText(text);
        let tokenIndex = 0;

        this.clearTextLipSync();
        if (tokens.length === 0) {
            return;
        }

        this.isTextLipSyncActive = true;

        const playNextToken = () => {
            if (!this.isTextLipSyncActive) {
                return;
            }

            const token = tokens[tokenIndex];
            if (!token) {
                this.clearTextLipSync();
                this.clearLipSyncTimer();
                this.pushSpeechCue(this.createSilenceCue());
                return;
            }

            this.startWordLipSync(token, rate);
            tokenIndex += 1;

            const tokenDuration = this.estimateWordDuration(token, rate);
            const gap = /[,.!?;:]$/.test(token) ? 90 : 35;
            this.lipSyncTokenTimer = window.setTimeout(playNextToken, tokenDuration + gap);
        };

        this.lipSyncTokenTimer = window.setTimeout(playNextToken, Math.max(startDelayMs || 0, 0));
    },

    startSTT: function (dotnet, lang) {
        if (this.isRecording || !dotnet) return;

        const SR = window.SpeechRecognition || window.webkitSpeechRecognition;
        if (!SR) {
            alert("SpeechRecognition not supported");
            return;
        }

        this.recognition = new SR();
        this.recognition.lang = lang || navigator.language || "en-US";
        this.recognition.continuous = true;
        this.recognition.interimResults = false;

        this.recognition.onresult = (e) => {
            const text = e.results[e.results.length - 1][0].transcript;

            try {
                dotnet.invokeMethodAsync("ReceiveText", text);
            } catch (err) {
                console.warn("STT callback failed:", err);
            }
        };

        this.recognition.onend = () => {
            this.isRecording = false;
            if (window.avatarAssistant && window.avatarAssistant.setMood) {
                window.avatarAssistant.setMood("idle");
            }
            try {
                dotnet.invokeMethodAsync("MicStopped");
            } catch (err) {
                console.warn("Mic stop callback failed:", err);
            }
        };

        this.recognition.start();
        this.isRecording = true;
    },

    stopSTT: function () {
        if (this.recognition && this.isRecording) {
            this.recognition.stop();
            this.isRecording = false;
        }
    },

    startTTS: async function (text, lang) {
        if (!text) return;
        if (!window.speechSynthesis || !window.SpeechSynthesisUtterance) {
            console.warn("Speech synthesis is not supported in this browser.");
            return;
        }

        speechSynthesis.cancel();
        this.clearAllLipSync();
        this.hasSpeechBoundary = false;

        if (window.avatarAssistant && typeof window.avatarAssistant.speak === "function") {
            try {
                const handled = await window.avatarAssistant.speak(text, lang);
                if (handled) {
                    return;
                }
            } catch (err) {
                console.warn("TalkingHead TTS failed, using browser speech fallback:", err);
            }
        }

        const msg = new SpeechSynthesisUtterance(text);
        msg.lang = lang || navigator.language || "en-US";
        msg.voice = await this.getPreferredTtsVoice(msg.lang);
        msg.rate = 0.92;
        msg.pitch = 1.08;
        msg.volume = 1;
        this.currentTtsRate = msg.rate;

        msg.onstart = () => {
            if (window.avatarAssistant && window.avatarAssistant.onSpeechStart) {
                window.avatarAssistant.onSpeechStart();
            }

            const firstToken = this.tokenizeLipSyncText(text)[0] || "";
            this.scheduleWordLipSync(firstToken, this.currentTtsRate, 35);
            this.clearTextLipSync();
            this.lipSyncTokenTimer = window.setTimeout(() => {
                if (!this.hasSpeechBoundary) {
                    this.startTextLipSync(text, this.currentTtsRate, 0);
                }
            }, 650);
        };

        msg.onboundary = (event) => {
            if (event && typeof event.charIndex === "number") {
                this.hasSpeechBoundary = true;
                this.clearTextLipSync();
                const currentWord = this.findWordAtIndex(text, event.charIndex);
                this.scheduleWordLipSync(currentWord, this.currentTtsRate, 20);
            } else if (window.avatarAssistant && window.avatarAssistant.onSpeechProgress) {
                window.avatarAssistant.onSpeechProgress(0.45);
            }
        };

        msg.onend = () => {
            this.clearAllLipSync();
            if (window.avatarAssistant && window.avatarAssistant.onSpeechEnd) {
                window.avatarAssistant.onSpeechEnd();
            }
        };

        speechSynthesis.speak(msg);
    }
};
