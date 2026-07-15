console.log("ERP Avatar Babylon JS loaded");

window.avatarAssistant = window.avatarAssistant || {
    isReady: function () { return false; },
    setMood: function () { },
    reactToReply: function () { },
    reactToResult: function () { },
    beginProcessing: function () { },
    endProcessing: function () { },
    onSpeechStart: function () { },
    onSpeechProgress: function () { },
    onSpeechEnd: function () { }
};

(function () {
    if (window.__erpAvatarRuntime && typeof window.__erpAvatarRuntime.dispose === "function") {
        try {
            window.__erpAvatarRuntime.dispose();
        } catch (error) {
            console.warn("Previous avatar runtime dispose failed", error);
        }
    }

    const canvas = document.getElementById("avatarCanvas");
    const avatarShell = document.getElementById("avatarShell");
    const mouthOverlay = document.getElementById("avatarMouth");
    const processingOverlay = document.getElementById("avatarProcessing");
    if (!canvas) {
        return;
    }

    const engine = new BABYLON.Engine(canvas, true, {
        preserveDrawingBuffer: true,
        stencil: true
    });

    const scene = new BABYLON.Scene(engine);
    scene.clearColor = new BABYLON.Color4(0, 0, 0, 0);

    const camera = new BABYLON.FreeCamera(
        "avatarCamera",
        new BABYLON.Vector3(0, 1.63, 0.34),
        scene
    );
    camera.minZ = 0.01;
    camera.maxZ = 100;
    camera.fov = 0.72;
    camera.upVector = BABYLON.Vector3.Up();
    camera.inputs.clear();

    const hemiLight = new BABYLON.HemisphericLight(
        "hemi",
        new BABYLON.Vector3(0, 1, 0),
        scene
    );
    hemiLight.intensity = 1.1;

    const frontLight = new BABYLON.DirectionalLight(
        "front",
        new BABYLON.Vector3(0.05, -0.1, -1),
        scene
    );
    frontLight.position = new BABYLON.Vector3(0, 1.8, 1.2);
    frontLight.intensity = 1.1;

    let disposed = false;
    let avatarLoaded = false;
    let speakingActive = false;
    let listeningActive = false;
    let processingActive = false;
    let mouthOpen = 0;
    let mouthTarget = 0;
    let activeViseme = "sil";
    let visemeStrength = 0;
    let visemeStrengthTarget = 0;
    let headNode = null;
    let neckNode = null;
    let leftEyeNode = null;
    let rightEyeNode = null;
    const morphTargets = new Map();
    let usingMorphLipSync = false;
    let currentMood = "idle";
    let moodStartedAt = Date.now();
    let blinkUntil = 0;
    const expressionCurrent = {};
    const expressionTarget = {};
    const lipTargetNames = [
        "mouthOpen",
        "jawOpen",
        "viseme_sil",
        "viseme_PP",
        "viseme_FF",
        "viseme_TH",
        "viseme_DD",
        "viseme_kk",
        "viseme_CH",
        "viseme_SS",
        "viseme_nn",
        "viseme_RR",
        "viseme_aa",
        "viseme_E",
        "viseme_I",
        "viseme_O",
        "viseme_U"
    ];
    const expressionNames = [
        "mouthSmile",
        "mouthSmileLeft",
        "mouthSmileRight",
        "mouthFrownLeft",
        "mouthFrownRight",
        "mouthPucker",
        "mouthFunnel",
        "mouthPressLeft",
        "mouthPressRight",
        "mouthShrugUpper",
        "mouthShrugLower",
        "browInnerUp",
        "browOuterUpLeft",
        "browOuterUpRight",
        "browDownLeft",
        "browDownRight",
        "eyeWideLeft",
        "eyeWideRight",
        "eyeSquintLeft",
        "eyeSquintRight",
        "cheekSquintLeft",
        "cheekSquintRight",
        "eyesLookUp",
        "eyesLookDown",
        "eyesClosed",
        "eyeBlinkLeft",
        "eyeBlinkRight"
    ];

    const expressionMap = {
        idle: {
            mouthSmile: 0.18,
            mouthSmileLeft: 0.08,
            mouthSmileRight: 0.08,
            browInnerUp: 0.06,
            eyeWideLeft: 0.05,
            eyeWideRight: 0.05
        },
        listening: {
            browInnerUp: 0.22,
            browOuterUpLeft: 0.16,
            browOuterUpRight: 0.16,
            eyeWideLeft: 0.28,
            eyeWideRight: 0.28,
            mouthSmile: 0.16
        },
        thinking: {
            browInnerUp: 0.34,
            browOuterUpLeft: 0.12,
            browOuterUpRight: 0.12,
            eyesLookUp: 0.18,
            mouthPucker: 0.14,
            mouthPressLeft: 0.08,
            mouthPressRight: 0.08
        },
        speaking: {
            browInnerUp: 0.1,
            eyeWideLeft: 0.08,
            eyeWideRight: 0.08,
            mouthSmile: 0.08
        },
        smile: {
            mouthSmile: 0.58,
            mouthSmileLeft: 0.38,
            mouthSmileRight: 0.38,
            cheekSquintLeft: 0.16,
            cheekSquintRight: 0.16,
            eyeSquintLeft: 0.08,
            eyeSquintRight: 0.08
        },
        sad: {
            browInnerUp: 0.62,
            browOuterUpLeft: 0.28,
            browOuterUpRight: 0.28,
            mouthFrownLeft: 0.56,
            mouthFrownRight: 0.56,
            eyesLookDown: 0.22,
            eyeWideLeft: 0,
            eyeWideRight: 0
        },
        confused: {
            browInnerUp: 0.3,
            browOuterUpLeft: 0.28,
            browOuterUpRight: 0.06,
            eyeWideLeft: 0.16,
            eyeWideRight: 0.08,
            mouthPucker: 0.12,
            mouthFrownLeft: 0.12
        },
        success: {
            mouthSmile: 0.72,
            mouthSmileLeft: 0.48,
            mouthSmileRight: 0.48,
            cheekSquintLeft: 0.22,
            cheekSquintRight: 0.22,
            eyeSquintLeft: 0.12,
            eyeSquintRight: 0.12,
            browOuterUpLeft: 0.12,
            browOuterUpRight: 0.12
        },
        "database-success": {
            mouthSmile: 0.64,
            mouthSmileLeft: 0.44,
            mouthSmileRight: 0.44,
            cheekSquintLeft: 0.18,
            cheekSquintRight: 0.18,
            browInnerUp: 0.16,
            eyeWideLeft: 0.08,
            eyeWideRight: 0.08
        },
        "form-generated": {
            mouthSmile: 0.36,
            mouthSmileLeft: 0.22,
            mouthSmileRight: 0.22,
            browInnerUp: 0.34,
            eyeWideLeft: 0.2,
            eyeWideRight: 0.2
        },
        error: {
            browInnerUp: 0.46,
            browOuterUpLeft: 0.16,
            browOuterUpRight: 0.16,
            mouthFrownLeft: 0.42,
            mouthFrownRight: 0.42,
            eyesLookDown: 0.1
        },
        "unclear-intent": {
            browInnerUp: 0.42,
            browOuterUpLeft: 0.22,
            browOuterUpRight: 0.22,
            mouthFrownLeft: 0.22,
            mouthFrownRight: 0.22,
            mouthPucker: 0.08,
            eyeWideLeft: 0.12,
            eyeWideRight: 0.12
        }
    };

    const moodMap = {
        idle: {
            glow: "0 0 0 0 rgba(122,125,249,0)",
            border: "rgba(255,255,255,0.18)",
            filter: "brightness(1)"
        },
        listening: {
            glow: "0 0 0 4px rgba(255,138,101,0.38)",
            border: "rgba(255,188,143,0.56)",
            filter: "brightness(1.03)"
        },
        thinking: {
            glow: "0 0 0 5px rgba(255,209,102,0.32)",
            border: "rgba(255,225,153,0.52)",
            filter: "brightness(1.04)"
        },
        speaking: {
            glow: "0 0 0 5px rgba(77,208,225,0.34)",
            border: "rgba(145,240,255,0.58)",
            filter: "brightness(1.05)"
        },
        smile: {
            glow: "0 0 0 5px rgba(123,211,137,0.26)",
            border: "rgba(171,235,180,0.56)",
            filter: "brightness(1.06)"
        },
        sad: {
            glow: "0 0 0 5px rgba(96,165,250,0.24)",
            border: "rgba(147,197,253,0.5)",
            filter: "brightness(0.96) saturate(0.95)"
        },
        confused: {
            glow: "0 0 0 5px rgba(255,183,77,0.26)",
            border: "rgba(255,213,128,0.56)",
            filter: "brightness(1.02)"
        },
        success: {
            glow: "0 0 0 5px rgba(123,211,137,0.34)",
            border: "rgba(171,235,180,0.6)",
            filter: "brightness(1.08)"
        },
        error: {
            glow: "0 0 0 5px rgba(255,107,107,0.3)",
            border: "rgba(255,152,152,0.58)",
            filter: "brightness(0.98)"
        },
        "form-generated": {
            glow: "0 0 0 5px rgba(186,140,255,0.33)",
            border: "rgba(214,184,255,0.62)",
            filter: "brightness(1.05)"
        },
        "database-success": {
            glow: "0 0 0 5px rgba(94,234,212,0.34)",
            border: "rgba(154,246,228,0.62)",
            filter: "brightness(1.08)"
        },
        "unclear-intent": {
            glow: "0 0 0 5px rgba(255,183,77,0.32)",
            border: "rgba(255,213,128,0.58)",
            filter: "brightness(1.02)"
        }
    };

    function applyMood(nextMood) {
        currentMood = nextMood || "idle";
        moodStartedAt = Date.now();
        const config = moodMap[currentMood] || moodMap.idle;
        setExpression(currentMood);

        if (avatarShell) {
            avatarShell.style.boxShadow = config.glow;
            avatarShell.style.borderColor = config.border;
            avatarShell.style.filter = config.filter;
        }

        if (processingOverlay) {
            processingOverlay.style.opacity = currentMood === "thinking" ? "1" : "0";
        }
    }

    function restoreBaseMood() {
        if (speakingActive) {
            applyMood("speaking");
            return;
        }

        if (processingActive) {
            applyMood("thinking");
            return;
        }

        if (listeningActive) {
            applyMood("listening");
            return;
        }

        applyMood("idle");
    }

    function normalizeMaterials() {
        for (const material of scene.materials) {
            if (!material) {
                continue;
            }

            if (material.getClassName && material.getClassName() === "PBRMaterial") {
                material.backFaceCulling = true;
                if (material.name && material.name.includes("Wolf3D_Glasses")) {
                    material.transparencyMode = BABYLON.PBRMaterial.PBRMATERIAL_ALPHABLEND;
                    material.alpha = 0.35;
                }
            }
        }
    }

    function collectMorphTargets(meshes) {
        morphTargets.clear();
        usingMorphLipSync = false;

        for (const mesh of meshes) {
            const manager = mesh.morphTargetManager;
            if (!manager) {
                continue;
            }

            for (let i = 0; i < manager.numTargets; i++) {
                const target = manager.getTarget(i);
                if (target && target.name) {
                    if (!morphTargets.has(target.name)) {
                        morphTargets.set(target.name, []);
                    }
                    morphTargets.get(target.name).push(target);
                }
            }
        }

        usingMorphLipSync = morphTargets.has("mouthOpen");
    }

    function setMorph(name, value) {
        const targets = morphTargets.get(name);
        if (targets) {
            for (const target of targets) {
                target.influence = value;
            }
        }
    }

    function setExpression(mood) {
        const target = expressionMap[mood] || expressionMap.idle;
        for (const name of expressionNames) {
            expressionTarget[name] = target[name] || 0;
        }

        if (["idle", "smile", "listening", "thinking", "speaking", "success", "database-success", "form-generated"].includes(mood)) {
            expressionTarget.browDownLeft = 0;
            expressionTarget.browDownRight = 0;
            expressionTarget.mouthFrownLeft = 0;
            expressionTarget.mouthFrownRight = 0;
        }

        if (mood === "listening" || mood === "thinking") {
            blinkUntil = 0;
        }
    }

    function updateExpressions(elapsed) {
        for (const name of expressionNames) {
            const current = expressionCurrent[name] || 0;
            const target = expressionTarget[name] || 0;
            expressionCurrent[name] = current + ((target - current) * 0.2);
            setMorph(name, expressionCurrent[name]);
        }

        const shouldBlink =
            currentMood !== "speaking" &&
            currentMood !== "error" &&
            currentMood !== "unclear-intent" &&
            Math.sin(elapsed * 1.3) > 0.985;

        if (shouldBlink) {
            blinkUntil = Date.now() + 120;
        }

        const blink = Date.now() < blinkUntil ? 0.85 : 0;
        setMorph("eyeBlinkLeft", Math.max(expressionCurrent.eyeBlinkLeft || 0, blink));
        setMorph("eyeBlinkRight", Math.max(expressionCurrent.eyeBlinkRight || 0, blink));
        setMorph("eyesClosed", Math.max(expressionCurrent.eyesClosed || 0, blink * 0.45));
    }

    function clearLipMorphs() {
        for (const name of lipTargetNames) {
            setMorph(name, 0);
        }
    }

    function setMouthTarget(value) {
        mouthTarget = Math.max(0, Math.min(1, value));
    }

    function setSpeechCue(cue) {
        const nextCue = cue || {};
        activeViseme = nextCue.viseme || "sil";
        visemeStrengthTarget = Math.max(0, Math.min(1, nextCue.emphasis ?? nextCue.mouthOpen ?? 0));
        setMouthTarget(nextCue.mouthOpen ?? 0);
    }

    function updateLipSync() {
        mouthOpen += (mouthTarget - mouthOpen) * 0.58;
        visemeStrength += (visemeStrengthTarget - visemeStrength) * 0.52;

        if (usingMorphLipSync) {
            clearLipMorphs();
            const open = Math.max(0, Math.min(1, mouthOpen));
            setMorph("mouthOpen", open);
            setMorph("jawOpen", open * 0.72);

            const weights = {
                sil: Math.max(0, 1 - (open * 2.4)),
                PP: 0,
                FF: 0,
                TH: 0,
                DD: 0,
                kk: 0,
                CH: 0,
                SS: 0,
                nn: 0,
                RR: 0,
                aa: 0,
                E: 0,
                I: 0,
                O: 0,
                U: 0
            };

            if (weights[activeViseme] !== undefined) {
                weights[activeViseme] = Math.max(visemeStrength, open * 0.4);
            }

            weights.aa = Math.max(weights.aa, open * 0.22);
            weights.O = Math.max(weights.O, open * 0.12);
            weights.U = Math.max(weights.U, open * 0.08);

            setMorph("viseme_sil", weights.sil);
            setMorph("viseme_PP", weights.PP);
            setMorph("viseme_FF", weights.FF);
            setMorph("viseme_TH", weights.TH);
            setMorph("viseme_DD", weights.DD);
            setMorph("viseme_kk", weights.kk);
            setMorph("viseme_CH", weights.CH);
            setMorph("viseme_SS", weights.SS);
            setMorph("viseme_nn", weights.nn);
            setMorph("viseme_RR", weights.RR);
            setMorph("viseme_aa", weights.aa);
            setMorph("viseme_E", weights.E);
            setMorph("viseme_I", weights.I);
            setMorph("viseme_O", weights.O);
            setMorph("viseme_U", weights.U);
        }

        if (mouthOverlay) {
            const visible = !usingMorphLipSync && mouthOpen > 0.04;
            mouthOverlay.style.opacity = visible ? "1" : "0";
            mouthOverlay.style.width = `${16 - (mouthOpen * 3)}px`;
            mouthOverlay.style.height = `${4 + (mouthOpen * 14)}px`;
            mouthOverlay.style.background = visible ? "rgba(68,16,16,0.9)" : "rgba(68,16,16,0)";
            mouthOverlay.style.boxShadow = visible ? "0 0 8px rgba(255,255,255,0.08)" : "none";
        }
    }

    function fitAvatarPose() {
        const leftEye = leftEyeNode?.getAbsolutePosition() ?? new BABYLON.Vector3(0.034, 1.634, 0.103);
        const rightEye = rightEyeNode?.getAbsolutePosition() ?? new BABYLON.Vector3(-0.034, 1.634, 0.103);
        const head = headNode?.getAbsolutePosition() ?? new BABYLON.Vector3(0, 1.557, 0.025);
        const neck = neckNode?.getAbsolutePosition() ?? new BABYLON.Vector3(0, 1.469, 0.003);

        const eyeCenter = BABYLON.Vector3.Center(leftEye, rightEye);
        const faceForward = BABYLON.Vector3.TransformNormal(
            new BABYLON.Vector3(0, 0, 1),
            headNode?.getWorldMatrix() || BABYLON.Matrix.Identity()
        ).normalize();
        const faceUp = head.subtract(neck).normalize();
        const headHeight = Math.max(BABYLON.Vector3.Distance(head, neck), 0.08);

        camera.position.copyFrom(
            eyeCenter
                .add(faceForward.scale(0.27))
                .add(faceUp.scale(0.01))
        );

        camera.setTarget(
            eyeCenter
                .add(faceUp.scale(-headHeight * 0.22))
                .add(faceForward.scale(-0.025))
        );

        if (mouthOverlay) {
            mouthOverlay.style.top = "69%";
        }
    }

    BABYLON.SceneLoader.ImportMesh(
        null,
        "/models/",
        "brunette.glb?v=20260415l",
        scene,
        function (meshes) {
            const rootTransform = scene.getNodeByName("GLTF_SceneRootNode");
            if (rootTransform) {
                rootTransform.rotationQuaternion = null;
            }

            headNode = scene.getNodeByName("Head");
            neckNode = scene.getNodeByName("Neck");
            leftEyeNode = scene.getNodeByName("LeftEye");
            rightEyeNode = scene.getNodeByName("RightEye");

            scene.stopAllAnimations();
            for (const animationGroup of scene.animationGroups) {
                animationGroup.stop();
                animationGroup.reset();
            }

            normalizeMaterials();
            collectMorphTargets(meshes);
            fitAvatarPose();
            avatarLoaded = true;
            applyMood(currentMood);

            console.log("Avatar debug", {
                usingMorphLipSync,
                headNode: headNode ? headNode.name : null,
                neckNode: neckNode ? neckNode.name : null,
                leftEyeNode: leftEyeNode ? leftEyeNode.name : null,
                rightEyeNode: rightEyeNode ? rightEyeNode.name : null,
                morphTargets: [...morphTargets.entries()].slice(0, 20).map(([name, targets]) => `${name}:${targets.length}`)
            });
        },
        null,
        function (_scene, message, exception) {
            console.error("Failed to load brunette.glb", message, exception);
        }
    );

    window.avatarAssistant.isReady = function () {
        return avatarLoaded && !disposed;
    };

    window.avatarAssistant.setMood = function (nextMood) {
        listeningActive = nextMood === "listening";
        if (nextMood !== "listening") {
            listeningActive = false;
        }
        if (nextMood === "thinking") {
            processingActive = true;
        }
        applyMood(nextMood);
    };

    window.avatarAssistant.reactToReply = function (action) {
        const mapped = (action || "").toLowerCase();
        if (mapped === "create" || mapped === "edit" || mapped === "delete") {
            window.avatarAssistant.reactToResult("form-generated");
            return;
        }

        if (mapped === "check") {
            window.avatarAssistant.reactToResult("database-success");
            return;
        }

        window.avatarAssistant.reactToResult("success");
    };

    window.avatarAssistant.reactToResult = function (resultType) {
        const nextMood = moodMap[resultType] ? resultType : "success";
        applyMood(nextMood);

        window.setTimeout(() => {
            restoreBaseMood();
        }, nextMood === "error" ? 2200 : 1800);
    };

    window.avatarAssistant.reactToUserPunctuation = function (message) {
        const trimmed = (message || "").trim();
        if (!trimmed) {
            return;
        }

        const lastCharacter = trimmed.slice(-1);
        const mood = lastCharacter === "?"
            ? "confused"
            : lastCharacter === "!"
                ? "sad"
                : "smile";

        applyMood(mood);
    };

    window.avatarAssistant.beginProcessing = function () {
        processingActive = true;
        applyMood("thinking");
    };

    window.avatarAssistant.endProcessing = function () {
        processingActive = false;
        restoreBaseMood();
    };

    window.avatarAssistant.onSpeechStart = function () {
        speakingActive = true;
        listeningActive = false;
        setSpeechCue({
            mouthOpen: 0.24,
            viseme: "sil",
            emphasis: 0.1
        });
        applyMood("speaking");
    };

    window.avatarAssistant.setSpeechCue = function (cue) {
        speakingActive = true;
        setSpeechCue(cue);
    };

    window.avatarAssistant.onSpeechProgress = function (strength) {
        speakingActive = true;
        setSpeechCue({
            mouthOpen: 0.18 + ((typeof strength === "number" ? strength : 0.4) * 0.5),
            viseme: activeViseme,
            emphasis: typeof strength === "number" ? strength : visemeStrengthTarget
        });
    };

    window.avatarAssistant.onSpeechEnd = function () {
        speakingActive = false;
        setSpeechCue({
            mouthOpen: 0,
            viseme: "sil",
            emphasis: 0
        });
        clearLipMorphs();
        restoreBaseMood();
    };

    applyMood("idle");

    engine.runRenderLoop(() => {
        if (disposed) {
            return;
        }

        const elapsed = (Date.now() - moodStartedAt) / 1000;
        if (avatarShell) {
            let offsetY = 0;
            let scale = 1;
            let rotate = 0;

            if (currentMood === "listening") {
                scale = 1 + (Math.sin(elapsed * 5.2) * 0.02);
                offsetY = Math.sin(elapsed * 5.2) * -1.4;
            } else if (currentMood === "thinking") {
                scale = 1 + (Math.sin(elapsed * 4.2) * 0.015);
                offsetY = Math.sin(elapsed * 3.6) * -2.2;
            } else if (currentMood === "speaking") {
                scale = 1 + Math.min(0.03, mouthOpen * 0.035);
                offsetY = Math.sin(elapsed * 8.5) * -0.8;
            } else if (currentMood === "success" || currentMood === "database-success" || currentMood === "form-generated") {
                scale = 1 + (Math.sin(elapsed * 9) * 0.018);
                offsetY = Math.sin(elapsed * 9) * -1.2;
            } else if (currentMood === "error" || currentMood === "unclear-intent") {
                rotate = Math.sin(elapsed * 14) * 1.6;
                offsetY = Math.sin(elapsed * 7) * -0.5;
            }

            avatarShell.style.transform = `translateY(${offsetY}px) scale(${scale}) rotate(${rotate}deg)`;
        }

        updateExpressions(elapsed);

        if (processingOverlay) {
            const dots = processingOverlay.querySelectorAll(".avatar-dot");
            dots.forEach((dot, index) => {
                const phase = Math.max(0.3, 0.35 + Math.sin((elapsed * 7) - (index * 0.9)) * 0.65);
                dot.style.opacity = currentMood === "thinking" ? String(Math.min(1, phase)) : "0";
                dot.style.transform = currentMood === "thinking"
                    ? `translateY(${Math.sin((elapsed * 7) - (index * 0.9)) * -3}px) scale(${0.9 + (phase * 0.18)})`
                    : "translateY(0px) scale(1)";
            });
        }

        updateLipSync();
        scene.render();
    });

    window.addEventListener("resize", () => {
        if (!disposed) {
            engine.resize();
        }
    });

    window.__erpAvatarRuntime = {
        dispose: function () {
            disposed = true;

            try {
                engine.stopRenderLoop();
            } catch {
            }

            try {
                scene.dispose();
            } catch {
            }

            try {
                engine.dispose();
            } catch {
            }
        }
    };
})();
