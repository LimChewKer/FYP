import { TalkingHead } from "talkinghead";
import { HeadTTS } from "https://cdn.jsdelivr.net/npm/@met4citizen/headtts@1.3/+esm";

console.log("ERP TalkingHead avatar module loaded");

const avatarShell = document.getElementById("avatarShell");
const avatarScene = document.getElementById("avatarScene");

window.avatarAssistant = window.avatarAssistant || {};

if (window.__erpAvatarRuntime && typeof window.__erpAvatarRuntime.dispose === "function") {
    try {
        window.__erpAvatarRuntime.dispose();
    } catch (error) {
        console.warn("Previous avatar runtime dispose failed", error);
    }
}

if (!avatarShell || !avatarScene) {
    window.avatarAssistant.setMood = function () { };
    window.avatarAssistant.reactToReply = function () { };
    window.avatarAssistant.onSpeechStart = function () { };
    window.avatarAssistant.onSpeechProgress = function () { };
    window.avatarAssistant.onSpeechEnd = function () { };
    window.avatarAssistant.speak = async function () { return false; };
} else {
    const state = {
        disposed: false,
        head: null,
        headPromise: null,
        headtts: null,
        headttsPromise: null,
        speaking: false
    };

    const glowMap = {
        idle: "0 0 0 0 rgba(122,125,249,0)",
        listening: "0 0 0 4px rgba(255,138,101,0.35)",
        speaking: "0 0 0 4px rgba(77,208,225,0.35)",
        help: "0 0 0 4px rgba(255,209,102,0.35)",
        create: "0 0 0 4px rgba(123,211,137,0.35)",
        check: "0 0 0 4px rgba(247,143,179,0.35)"
    };

    function applyGlow(nextMood) {
        avatarShell.style.boxShadow = glowMap[nextMood] || glowMap.idle;
    }

    function mapMood(nextMood) {
        switch ((nextMood || "").toLowerCase()) {
            case "create":
                return "happy";
            case "help":
                return "love";
            case "check":
                return "neutral";
            case "speaking":
                return "happy";
            default:
                return "neutral";
        }
    }

    function setTalkingHeadMood(nextMood) {
        applyGlow(nextMood);

        if (!state.head) {
            return;
        }

        try {
            state.head.setMood(mapMood(nextMood));
        } catch (error) {
            console.warn("TalkingHead setMood failed", error);
        }
    }

    function setFixedValue(name, value) {
        if (!state.head || typeof state.head.setFixedValue !== "function") {
            return;
        }

        try {
            state.head.setFixedValue(name, value);
        } catch (error) {
            console.warn("TalkingHead fixed value failed", name, error);
        }
    }

    function setApproximateMouth(amount) {
        const clamped = Math.max(0, Math.min(1, amount));
        const active = clamped > 0.02;

        setFixedValue("jawOpen", active ? clamped : null);
        setFixedValue("mouthClose", active ? Math.max(0, 0.2 - (clamped * 0.15)) : null);
    }

    async function ensureHeadReady() {
        if (state.headPromise) {
            return state.headPromise;
        }

        state.headPromise = (async () => {
            avatarScene.innerHTML = "";

            const head = new TalkingHead(avatarScene, {
                cameraView: "head",
                cameraDistance: 0.02,
                cameraY: 0.02,
                cameraRotateX: -0.18,
                cameraRotateY: 0,
                cameraRotateEnable: false,
                cameraPanEnable: false,
                cameraZoomEnable: false,
                modelMovementFactor: 0,
                modelFPS: 30,
                avatarIdleHeadMove: 0,
                avatarSpeakingHeadMove: 0,
                avatarIdleEyeContact: 0.15,
                avatarSpeakingEyeContact: 0.45,
                lipsyncModules: ["en"],
                lightAmbientIntensity: 2,
                lightDirectIntensity: 20
            });

            await head.showAvatar({
                url: "/models/speed.glb?v=20260415f",
                body: "F",
                avatarMood: "neutral",
                avatarIgnoreCamera: false,
                lipsyncLang: "en",
                baseline: {
                    headRotateX: -0.18
                },
                retarget: {
                    head: { rx: -0.18 },
                    neck_02: { rx: -0.08 },
                    neck_01: { rx: -0.04 }
                },
                avatarIdleEyeContact: 0.15,
                avatarSpeakingEyeContact: 0.45,
                avatarSpeakingHeadMove: 0,
                avatarIdleHeadMove: 0
            });

            state.head = head;
            setTalkingHeadMood("idle");
            return head;
        })().catch(error => {
            console.error("TalkingHead avatar init failed", error);
            state.headPromise = null;
            throw error;
        });

        return state.headPromise;
    }

    async function ensureHeadTtsReady() {
        if (state.headttsPromise) {
            return state.headttsPromise;
        }

        state.headttsPromise = (async () => {
            const head = await ensureHeadReady();

            const headtts = new HeadTTS({
                endpoints: ["webgpu", "wasm"],
                workerModule: "https://cdn.jsdelivr.net/npm/@met4citizen/headtts@1.3/modules/worker-tts.mjs",
                dictionaryURL: "https://cdn.jsdelivr.net/npm/@met4citizen/headtts@1.3/dictionaries/",
                languages: ["en-us"],
                voices: ["af_bella"],
                defaultVoice: "af_bella",
                defaultLanguage: "en-us"
            });

            headtts.onstart = () => {
                state.speaking = true;
                setTalkingHeadMood("speaking");
            };

            headtts.onmessage = (message) => {
                if (message.type === "audio") {
                    try {
                        head.speakAudio(message.data);
                    } catch (error) {
                        console.error("TalkingHead speakAudio failed", error);
                    }
                } else if (message.type === "error") {
                    console.error("HeadTTS message error", message.data?.error || message.data);
                }
            };

            headtts.onend = () => {
                state.speaking = false;
                setApproximateMouth(0);
                setTalkingHeadMood("idle");
            };

            headtts.onerror = (error) => {
                console.error("HeadTTS init failed", error);
            };

            await headtts.connect();
            headtts.setup({
                voice: "af_bella",
                language: "en-us",
                speed: 1,
                audioEncoding: "wav"
            });

            state.headtts = headtts;
            return headtts;
        })().catch(error => {
            console.error("HeadTTS setup failed", error);
            state.headttsPromise = null;
            return null;
        });

        return state.headttsPromise;
    }

    window.avatarAssistant.setMood = function (nextMood) {
        setTalkingHeadMood(nextMood);
    };

    window.avatarAssistant.reactToReply = function (action) {
        const nextMood = (action || "help").toLowerCase();
        setTalkingHeadMood(nextMood);

        window.setTimeout(() => {
            if (!state.speaking) {
                setTalkingHeadMood("idle");
            }
        }, 1600);
    };

    window.avatarAssistant.onSpeechStart = function () {
        state.speaking = true;
        setTalkingHeadMood("speaking");
        setApproximateMouth(0.3);
    };

    window.avatarAssistant.onSpeechProgress = function (strength) {
        state.speaking = true;
        setApproximateMouth(0.2 + (Math.max(0, Math.min(1, strength || 0.5)) * 0.5));
    };

    window.avatarAssistant.onSpeechEnd = function () {
        state.speaking = false;
        setApproximateMouth(0);
        setTalkingHeadMood("idle");
    };

    window.avatarAssistant.speak = async function (text) {
        if (!text) {
            return false;
        }

        try {
            const headtts = await ensureHeadTtsReady();
            if (!headtts) {
                return false;
            }

            await headtts.synthesize({
                input: text
            });
            return true;
        } catch (error) {
            console.warn("TalkingHead speak fallback to browser speech", error);
            return false;
        }
    };

    window.__erpAvatarRuntime = {
        dispose: function () {
            state.disposed = true;

            try {
                state.headtts?.close?.();
            } catch {
            }

            try {
                state.head?.stop?.();
            } catch {
            }

            avatarScene.innerHTML = "";
        }
    };

    applyGlow("idle");
    void ensureHeadReady();
}
