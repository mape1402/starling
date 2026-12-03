(() => {
    const svgNamespace = "http://www.w3.org/2000/svg";
    const map = document.getElementById("balance-map");
    const stage = document.querySelector(".starling-map-stage");
    const empty = document.getElementById("map-empty");
    const detail = document.getElementById("map-detail");
    const pauseButton = document.getElementById("map-pause");
    const recenterButton = document.getElementById("map-recenter");
    const connection = document.getElementById("map-connection");
    const revision = document.getElementById("map-revision");
    const metricTotal = document.getElementById("map-total");
    const metricActive = document.getElementById("map-active");
    const metricNoTarget = document.getElementById("map-no-target");
    const metricScopes = document.getElementById("map-scopes");
    const profileCount = document.getElementById("map-profile-count");
    const profileSearch = document.getElementById("map-profile-search");
    const profileResults = document.getElementById("map-profile-results");
    const profileList = document.getElementById("map-profile-list");
    const drawer = document.getElementById("candidate-inspector");
    const drawerTitle = document.getElementById("candidate-inspector-title");
    const drawerDescription = document.getElementById("candidate-inspector-description");
    let selected = null;
    let paused = false;
    let pendingSnapshot = null;
    let currentSnapshot = null;
    let selectedProfileId = new URLSearchParams(window.location.search).get("profile");
    let profileQuery = "";
    let pan = { x: 0, y: 0 };
    let dragging = null;
    const canvas = { width: 1500, height: 620 };

    const svg = (name, attributes = {}) => {
        const element = document.createElementNS(svgNamespace, name);
        Object.entries(attributes).forEach(([key, value]) => element.setAttribute(key, String(value)));
        return element;
    };

    const label = (parent, text, x, y, className) => {
        const element = svg("text", { x, y, class: className });
        element.textContent = text;
        parent.append(element);
        return element;
    };

    const sum = (items, projection) => items.reduce((total, item) => total + projection(item), 0);
    const format = new Intl.NumberFormat();
    const oneDecimal = new Intl.NumberFormat(undefined, { maximumFractionDigits: 1 });
    const profileLabel = profileId => profileId.split(".").at(-1).replace(/([a-z])([A-Z])/g, "$1 $2");
    const strategyLabel = strategy => strategy === "adaptive-least-load" ? "adaptive load" : strategy.replaceAll("-", " ");
    const truncate = (value, maxLength) => value.length > maxLength ? `${value.slice(0, maxLength - 1)}…` : value;

    const setConnection = (text, kind) => {
        connection.textContent = text;
        connection.className = `z-status ${kind}`;
    };

    const renderProfileList = profiles => {
        if (!profiles.some(profile => profile.profileId === selectedProfileId)) {
            selectedProfileId = profiles[0]?.profileId ?? null;
        }

        profileCount.textContent = format.format(profiles.length);
        profileList.replaceChildren();
        const query = profileQuery.toLocaleLowerCase();
        const matching = profiles
            .filter(profile => !query || profile.profileId.toLocaleLowerCase().includes(query) || profileLabel(profile.profileId).toLocaleLowerCase().includes(query))
            .sort((left, right) => {
                if (left.profileId === selectedProfileId) return -1;
                if (right.profileId === selectedProfileId) return 1;
                return left.profileId.localeCompare(right.profileId);
            });
        const visible = matching.slice(0, 12);

        profileResults.textContent = matching.length === 0
            ? "No matching profiles."
            : matching.length > visible.length
                ? `${format.format(matching.length)} matches · refine search to see more.`
                : query
                    ? `${format.format(matching.length)} matching profiles.`
                    : `${format.format(profiles.length)} available profiles.`;

        visible.forEach(profile => {
            const option = document.createElement("button");
            option.type = "button";
            option.className = "starling-profile-option";
            option.setAttribute("role", "option");
            option.setAttribute("aria-selected", String(profile.profileId === selectedProfileId));

            const name = document.createElement("strong");
            name.textContent = profileLabel(profile.profileId);
            const summary = document.createElement("small");
            summary.textContent = `${format.format(profile.selectionCount)} decisions · ${format.format(profile.scopes.length)} scopes`;
            option.append(name, summary);
            option.addEventListener("click", () => {
                if (selectedProfileId === profile.profileId) return;
                selectedProfileId = profile.profileId;
                selected = null;
                pan = { x: 0, y: 0 };
                profileQuery = "";
                profileSearch.value = "";
                drawer?.close?.();
                render(currentSnapshot);
            });
            profileList.append(option);
        });
    };

    const getNodes = snapshot => snapshot.profiles.flatMap(profile => profile.scopes.flatMap(scope =>
        scope.candidates.map(candidate => ({ profile, scope, candidate, key: `${profile.profileId}|${scope.scope}|${candidate.id}` }))));

    const showDetail = node => {
        if (!node) {
            detail.className = "starling-inspector-empty";
            detail.textContent = "No candidate selected.";
            if (drawerTitle) drawerTitle.textContent = "Candidate inspector";
            if (drawerDescription) drawerDescription.textContent = "Live evaluated values from the latest selection.";
            return;
        }

        const { candidate, scope, profile } = node;
        detail.className = "";
        detail.replaceChildren();
        if (drawerTitle) drawerTitle.textContent = candidate.id;
        if (drawerDescription) drawerDescription.textContent = `${profile.profileId} · ${scope.scope}`;
        const title = document.createElement("strong");
        title.textContent = candidate.id;
        const scopeLine = document.createElement("p");
        scopeLine.className = "z-card-caption";
        scopeLine.textContent = `${profile.profileId} · ${scope.scope}`;
        const state = document.createElement("span");
        state.className = "starling-detail-state";
        state.textContent = candidate.status;
        const list = document.createElement("dl");
        list.className = "starling-detail-list";
        [
            ["Selections", format.format(candidate.selectionCount)],
            ["Active assignments", format.format(candidate.activeAssignments)],
            ["Load", oneDecimal.format(candidate.load)],
            ["Latency", `${oneDecimal.format(candidate.latencyMilliseconds)} ms`],
            ["Error rate", `${oneDecimal.format(candidate.errorRate * 100)}%`],
            ["Effective weight", format.format(candidate.effectiveWeight)],
            ["Priority", format.format(candidate.effectivePriority)],
            ["Last selected", candidate.lastSelectedAt ? new Date(candidate.lastSelectedAt).toLocaleTimeString() : "Not yet"]
        ].forEach(([term, value]) => {
            const dt = document.createElement("dt");
            dt.textContent = term;
            const dd = document.createElement("dd");
            dd.textContent = value;
            list.append(dt, dd);
        });
        detail.append(title, scopeLine, state, list);
    };

    const render = snapshot => {
        currentSnapshot = snapshot;
        const profiles = snapshot.profiles || [];
        if (!profiles.some(profile => profile.profileId === selectedProfileId)) {
            selectedProfileId = profiles[0]?.profileId || null;
            selected = null;
        }

        renderProfileList(profiles);
        const profile = profiles.find(item => item.profileId === selectedProfileId) || null;
        const scopes = profile?.scopes || [];
        const nodes = profile ? getNodes({ profiles: [profile] }) : [];
        metricTotal.textContent = format.format(profile?.selectionCount || 0);
        metricActive.textContent = format.format(nodes.filter(node => node.candidate.status === "eligible").length);
        metricNoTarget.textContent = format.format(profile?.noTargetCount || 0);
        metricScopes.textContent = format.format(scopes.length);
        revision.textContent = `revision ${snapshot.revision}`;
        empty.hidden = nodes.length > 0;
        map.replaceChildren();

        const layout = [];
        let cursor = 70;
        [profile].filter(Boolean).forEach(profile => {
            const scopePoints = [];
            profile.scopes.forEach(scope => {
                const laneHeight = Math.max(150, (scope.candidates.length * 52) + 32);
                const candidatePoints = scope.candidates.map((candidate, index) => ({
                    candidate,
                    x: 1090,
                    y: cursor + 30 + (index * 52)
                }));
                scopePoints.push({ x: 580, y: cursor + (laneHeight / 2), scope, candidatePoints });
                cursor += laneHeight + 26;
            });
            const profileY = scopePoints.length === 0
                ? cursor
                : (scopePoints[0].y + scopePoints.at(-1).y) / 2;
            layout.push({ profilePoint: { x: 165, y: profileY, profile }, scopePoints });
            cursor += 40;
        });
        map.setAttribute("viewBox", `0 0 ${canvas.width} ${canvas.height}`);

        const grid = svg("g", { opacity: ".24" });
        for (let x = 20; x < canvas.width; x += 40) grid.append(svg("path", { d: `M ${x} 0 V ${canvas.height}`, stroke: "currentColor", "stroke-width": ".5" }));
        for (let y = 20; y < canvas.height; y += 40) grid.append(svg("path", { d: `M 0 ${y} H ${canvas.width}`, stroke: "currentColor", "stroke-width": ".5" }));

        const links = svg("g", { class: "starling-map-links" });
        const nodeLayer = svg("g", { class: "starling-map-nodes" });
        layout.forEach(({ profilePoint, scopePoints }) => {
            scopePoints.forEach(scopePoint => {
                links.append(svg("path", { d: `M ${profilePoint.x + 90} ${profilePoint.y} C 360 ${profilePoint.y}, 390 ${scopePoint.y}, ${scopePoint.x - 88} ${scopePoint.y}`, class: "starling-link" }));
                scopePoint.candidatePoints.forEach(candidatePoint => {
                    const width = Math.min(7, 1.5 + Math.log2(candidatePoint.candidate.selectionCount + 1));
                    links.append(svg("path", { d: `M ${scopePoint.x + 88} ${scopePoint.y} C 820 ${scopePoint.y}, 930 ${candidatePoint.y}, ${candidatePoint.x - 80} ${candidatePoint.y}`, class: "starling-link is-flow", "stroke-width": width }));
                    drawCandidate(nodeLayer, candidatePoint, profilePoint.profile, scopePoint.scope);
                });
                drawScope(nodeLayer, scopePoint);
            });
            drawProfile(nodeLayer, profilePoint);
        });
        const scene = svg("g", { id: "balance-map-scene", transform: `translate(${pan.x} ${pan.y})` });
        scene.append(grid, links, nodeLayer);
        map.append(scene);

        const selectedNode = nodes.find(node => node.key === selected) || null;
        if (!selectedNode && selected) selected = null;
        showDetail(selectedNode);
    };

    const roundedRect = (group, x, y, width, height, className) => group.append(svg("rect", { x, y, width, height, rx: 12, class: className }));

    const drawProfile = (layer, point) => {
        const group = svg("g", { transform: `translate(${point.x - 90} ${point.y - 30})`, class: "starling-profile-node" });
        roundedRect(group, 0, 0, 180, 60, "starling-profile-box");
        label(group, "PROFILE", 14, 20, "starling-node-kicker");
        label(group, truncate(profileLabel(point.profile.profileId), 22), 14, 42, "starling-node-title");
        layer.append(group);
    };

    const drawScope = (layer, point) => {
        const group = svg("g", { transform: `translate(${point.x - 88} ${point.y - 26})`, class: "starling-scope-node" });
        roundedRect(group, 0, 0, 176, 52, "starling-scope-box");
        label(group, truncate(point.scope.scope, 20), 13, 21, "starling-node-title");
        label(group, truncate(`${strategyLabel(point.scope.strategy)} · ${format.format(point.scope.selectionCount)}`, 28), 13, 39, "starling-node-caption");
        layer.append(group);
    };

    const drawCandidate = (layer, point, profile, scope) => {
        const candidate = point.candidate;
        const key = `${profile.profileId}|${scope.scope}|${candidate.id}`;
        const group = svg("g", { transform: `translate(${point.x - 80} ${point.y - 24})`, class: `starling-candidate-node is-${candidate.status}`, "data-node-key": key, tabindex: "0", role: "button", "aria-label": `Inspect ${candidate.id}, ${candidate.status}` });
        roundedRect(group, 0, 0, 160, 48, "starling-candidate-box");
        group.append(svg("circle", { cx: 16, cy: 17, r: 5, class: "starling-candidate-state" }));
        label(group, truncate(candidate.id, 16), 29, 22, "starling-node-title");
        label(group, `${format.format(candidate.selectionCount)} picks`, 14, 39, "starling-node-caption");
        const select = () => {
            selected = key;
            showDetail({ profile, scope, candidate, key });
            renderSelection();
            drawer?.open?.(group);
        };
        group.addEventListener("click", select);
        group.addEventListener("keydown", event => { if (event.key === "Enter" || event.key === " ") { event.preventDefault(); select(); } });
        layer.append(group);
    };

    const renderSelection = () => {
        map.querySelectorAll(".starling-candidate-node").forEach(node => node.classList.remove("is-selected"));
        if (!selected || !currentSnapshot) return;
        map.querySelectorAll(`.starling-candidate-node[data-node-key="${CSS.escape(selected)}"]`).forEach(node => node.classList.add("is-selected"));
    };

    const applyPan = () => map.querySelector("#balance-map-scene")?.setAttribute("transform", `translate(${pan.x} ${pan.y})`);

    stage.addEventListener("pointerdown", event => {
        if (event.button !== 0 || event.target.closest(".starling-candidate-node")) return;
        const bounds = map.getBoundingClientRect();
        dragging = {
            pointerId: event.pointerId,
            x: event.clientX,
            y: event.clientY,
            panX: pan.x,
            panY: pan.y,
            scaleX: canvas.width / bounds.width,
            scaleY: canvas.height / bounds.height
        };
        stage.setPointerCapture(event.pointerId);
        stage.classList.add("is-panning");
    });

    stage.addEventListener("pointermove", event => {
        if (!dragging || dragging.pointerId !== event.pointerId) return;
        pan = {
            x: dragging.panX + ((event.clientX - dragging.x) * dragging.scaleX),
            y: dragging.panY + ((event.clientY - dragging.y) * dragging.scaleY)
        };
        applyPan();
    });

    const stopDragging = event => {
        if (!dragging || dragging.pointerId !== event.pointerId) return;
        stage.releasePointerCapture(event.pointerId);
        dragging = null;
        stage.classList.remove("is-panning");
    };

    stage.addEventListener("pointerup", stopDragging);
    stage.addEventListener("pointercancel", stopDragging);
    recenterButton.addEventListener("click", () => { pan = { x: 0, y: 0 }; applyPan(); });

    profileSearch.addEventListener("input", () => {
        profileQuery = profileSearch.value.trim();
        renderProfileList(currentSnapshot?.profiles || []);
    });

    pauseButton.addEventListener("click", () => {
        paused = !paused;
        pauseButton.textContent = paused ? "Resume live view" : "Pause live view";
        pauseButton.setAttribute("aria-pressed", String(paused));
        if (!paused && pendingSnapshot) { const snapshot = pendingSnapshot; pendingSnapshot = null; render(snapshot); }
    });

    const receive = snapshot => {
        if (paused) { pendingSnapshot = snapshot; return; }
        render(snapshot);
    };

    fetch("/api/balance-map").then(response => response.ok ? response.json() : Promise.reject()).then(receive).catch(() => setConnection("Waiting for feed", "z-status-warning"));
    const stream = new EventSource("/api/balance-map/stream");
    stream.addEventListener("balance-map", event => { receive(JSON.parse(event.data)); setConnection("Live", "z-status-success"); });
    stream.onerror = () => setConnection("Reconnecting", "z-status-warning");
})();
