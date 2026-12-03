(() => {
    const root = document.querySelector("[data-starling-view]");
    if (!root) return;

    const view = root.dataset.starlingView;
    const format = new Intl.NumberFormat();
    const decimal = new Intl.NumberFormat(undefined, { maximumFractionDigits: 1 });
    const clock = new Intl.DateTimeFormat(undefined, { hour: "2-digit", minute: "2-digit", second: "2-digit" });
    const filters = {
        traffic: { profileId: "", rangeSeconds: 180 },
        candidates: { profileId: "" },
        events: { profileId: "" }
    };
    let snapshot = null;

    const byId = id => document.getElementById(id);
    const setText = (id, value) => {
        const element = byId(id);
        if (element) element.textContent = value;
    };
    const escape = value => String(value ?? "").replace(/[&<>'"]/g, character => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", "'": "&#39;", "\"": "&quot;" })[character]);
    const profileLabel = profileId => profileId.split(".").at(-1).replace(/([a-z])([A-Z])/g, "$1 $2");
    const strategyLabel = strategy => strategy === "adaptive-least-load" ? "adaptive load" : strategy.replaceAll("-", " ");
    const total = (items, selector) => items.reduce((sum, item) => sum + selector(item), 0);
    const isOutcome = (outcome, value) => outcome?.toLowerCase() === value.toLowerCase();
    const stateClass = value => String(value ?? "").toLowerCase().replace(/[^a-z]/g, "");
    const empty = (container, message) => { container.innerHTML = `<p class="starling-empty">${escape(message)}</p>`; };

    const updateConnection = (text, kind) => {
        document.querySelectorAll("[data-dashboard-connection]").forEach(element => {
            element.textContent = text;
            element.className = `z-status ${kind} starling-view-status`;
        });
    };

    const updateRevision = value => {
        document.querySelectorAll("[data-dashboard-revision]").forEach(element => element.textContent = `revision ${format.format(value)}`);
    };

    const candidates = (source, profileId = "") => source.profiles
        .filter(profile => !profileId || profile.profileId === profileId)
        .flatMap(profile => profile.scopes.flatMap(scope => scope.candidates.map(candidate => ({ profile, scope, candidate }))));

    const updateProfilePicker = (prefix, profiles, filter, rerender) => {
        const picker = byId(`${prefix}-profile-picker`);
        if (!picker) return;
        const trigger = byId(`${prefix}-profile-trigger`);
        const menu = byId(`${prefix}-profile-menu`);
        const input = byId(`${prefix}-profile-search`);
        const results = byId(`${prefix}-profile-results`);
        picker._starlingContext = { profiles, filter, rerender };

        if (!profiles.some(profile => profile.profileId === filter.profileId)) filter.profileId = "";

        const renderResults = () => {
            const context = picker._starlingContext;
            const query = input.value.trim().toLocaleLowerCase();
            const matches = context.profiles.filter(profile => !query || profile.profileId.toLocaleLowerCase().includes(query) || profileLabel(profile.profileId).toLocaleLowerCase().includes(query));
            const visible = matches.slice(0, 12);
            results.replaceChildren();

            const choose = profileId => {
                context.filter.profileId = profileId;
                input.value = "";
                menu.hidden = true;
                trigger.setAttribute("aria-expanded", "false");
                context.rerender();
            };
            const addOption = (label, detail, profileId, selected) => {
                const option = document.createElement("button");
                option.type = "button";
                option.className = "starling-profile-result";
                option.setAttribute("role", "option");
                option.setAttribute("aria-selected", String(selected));
                const name = document.createElement("strong");
                name.textContent = label;
                const copy = document.createElement("small");
                copy.textContent = detail;
                option.append(name, copy);
                option.addEventListener("click", () => choose(profileId));
                results.append(option);
            };

            addOption("All profiles", `${format.format(context.profiles.length)} available`, "", !context.filter.profileId);
            visible.forEach(profile => addOption(profileLabel(profile.profileId), profile.profileId, profile.profileId, profile.profileId === context.filter.profileId));
            if (!matches.length) {
                const message = document.createElement("p");
                message.textContent = "No matching profiles.";
                results.append(message);
            } else if (matches.length > visible.length) {
                const message = document.createElement("p");
                message.textContent = `${format.format(matches.length)} matches. Refine your search.`;
                results.append(message);
            }
        };

        const selected = profiles.find(profile => profile.profileId === filter.profileId);
        trigger.textContent = selected ? profileLabel(selected.profileId) : "All profiles";
        trigger.title = selected?.profileId ?? "All profiles";
        renderResults();

        if (picker.dataset.starlingPickerReady === "true") return;
        picker.dataset.starlingPickerReady = "true";
        picker._starlingRenderResults = renderResults;
        trigger.addEventListener("click", () => {
            menu.hidden = !menu.hidden;
            trigger.setAttribute("aria-expanded", String(!menu.hidden));
            if (!menu.hidden) {
                picker._starlingRenderResults();
                input.focus();
            }
        });
        input.addEventListener("input", () => picker._starlingRenderResults());
        input.addEventListener("keydown", event => {
            if (event.key !== "Escape") return;
            menu.hidden = true;
            trigger.setAttribute("aria-expanded", "false");
            trigger.focus();
        });
        document.addEventListener("click", event => {
            if (picker.contains(event.target)) return;
            menu.hidden = true;
            trigger.setAttribute("aria-expanded", "false");
        });
    };

    const renderTrafficChart = buckets => {
        const chart = byId("traffic-chart");
        if (!chart) return;
        const points = buckets.length
            ? buckets.map(bucket => ({ label: clock.format(new Date(bucket.bucketAt)), value: bucket.selectionCount, timestamp: bucket.bucketAt }))
            : [{ label: "Waiting", value: 0, timestamp: new Date().toISOString() }];
        chart.dispatchEvent(new CustomEvent("zoorce:chart:replace", {
            detail: { series: [{ name: "Selections", points }] }
        }));
    };

    const renderTraffic = source => {
        const filter = filters.traffic;
        updateProfilePicker("traffic", source.profiles, filter, rerender);
        document.querySelectorAll("[data-traffic-range]").forEach(button => button.classList.toggle("is-selected", Number(button.dataset.trafficRange) === filter.rangeSeconds));
        const scopedProfiles = source.profiles.filter(item => !filter.profileId || item.profileId === filter.profileId);
        const traffic = (source.trafficBuckets ?? []).filter(bucket => !filter.profileId || bucket.profileId === filter.profileId);
        const consolidated = Object.values(traffic.reduce((groups, bucket) => {
            const item = groups[bucket.bucketAt] ??= { ...bucket };
            if (item !== bucket) {
                item.selectionCount += bucket.selectionCount;
                item.selectedCount += bucket.selectedCount;
                item.noTargetCount += bucket.noTargetCount;
                item.faultedCount += bucket.faultedCount;
            }
            return groups;
        }, {}));
        const now = new Date(source.generatedAt).getTime();
        const visibleBuckets = consolidated.filter(bucket => new Date(bucket.bucketAt).getTime() >= now - filter.rangeSeconds * 1000);
        const visibleSelections = total(visibleBuckets, item => item.selectionCount);
        setText("traffic-total", format.format(total(scopedProfiles, item => item.selectionCount)));
        setText("traffic-rate", format.format(Math.round(visibleSelections * 60 / filter.rangeSeconds)));
        setText("traffic-no-target", format.format(total(scopedProfiles, item => item.noTargetCount)));
        setText("traffic-faulted", format.format(total(scopedProfiles, item => item.faultedCount)));
        setText("traffic-window", `Rolling ${filter.rangeSeconds < 60 ? `${filter.rangeSeconds}-second` : `${filter.rangeSeconds / 60}-minute`} window, grouped in five-second intervals.`);
        renderTrafficChart(visibleBuckets);

        const distribution = byId("traffic-distribution");
        const rows = candidates(source, filter.profileId).sort((left, right) => right.candidate.selectionCount - left.candidate.selectionCount);
        const allSelections = total(rows, row => row.candidate.selectionCount);
        if (!rows.length) return empty(distribution, "No candidates are available for this profile yet.");
        distribution.innerHTML = rows.map(row => {
            const percentage = allSelections === 0 ? 0 : row.candidate.selectionCount / allSelections * 100;
            return `<div class="starling-breakdown-row"><div class="starling-breakdown-meta"><strong title="${escape(row.candidate.id)}">${escape(row.candidate.id)}</strong><span>${format.format(row.candidate.selectionCount)} picks · ${decimal.format(percentage)}%</span></div><div class="starling-bar"><i style="width:${percentage.toFixed(2)}%"></i></div><span class="z-card-caption">${escape(row.scope.scope)} · ${escape(strategyLabel(row.scope.strategy))}</span></div>`;
        }).join("");
    };

    const renderCandidates = source => {
        const filter = filters.candidates;
        const state = byId("candidates-state")?.value ?? "";
        const query = byId("candidates-search")?.value.trim().toLocaleLowerCase() ?? "";
        updateProfilePicker("candidates", source.profiles, filter, rerender);
        const rows = candidates(source, filter.profileId)
            .filter(row => !state || row.candidate.status === state)
            .filter(row => !query || [row.candidate.id, row.scope.scope, row.profile.profileId].some(value => value.toLocaleLowerCase().includes(query)))
            .sort((left, right) => left.candidate.id.localeCompare(right.candidate.id));
        setText("candidates-visible", format.format(rows.length));
        setText("candidates-eligible", format.format(rows.filter(row => row.candidate.status === "eligible").length));
        setText("candidates-filtered", format.format(rows.filter(row => row.candidate.status === "filtered").length));
        setText("candidates-stale", format.format(rows.filter(row => row.candidate.status === "stale").length));
        setText("candidates-summary", `${format.format(rows.length)} matching candidate${rows.length === 1 ? "" : "s"}.`);
        const table = byId("candidates-table");
        if (!rows.length) {
            table.innerHTML = "<tr><td colspan=\"7\" class=\"is-muted\">No candidates match the current filters.</td></tr>";
            return;
        }
        table.innerHTML = rows.map(row => `<tr><td title="${escape(row.candidate.id)}"><strong>${escape(row.candidate.id)}</strong></td><td class="is-muted" title="${escape(row.profile.profileId)} · ${escape(row.scope.scope)}">${escape(profileLabel(row.profile.profileId))} · ${escape(row.scope.scope)}</td><td><span class="starling-state is-${stateClass(row.candidate.status)}">${escape(row.candidate.status)}</span></td><td class="is-number">${decimal.format(row.candidate.load)}</td><td class="is-number">${decimal.format(row.candidate.latencyMilliseconds)} ms</td><td class="is-number">${format.format(row.candidate.selectionCount)}</td><td><a class="z-button z-button-ghost z-button-sm" href="/?profile=${encodeURIComponent(row.profile.profileId)}">Map</a></td></tr>`).join("");
    };

    const renderEvents = source => {
        const filter = filters.events;
        const outcome = byId("events-outcome")?.value ?? "";
        const query = byId("events-search")?.value.trim().toLocaleLowerCase() ?? "";
        updateProfilePicker("events", source.profiles, filter, rerender);
        const events = source.events ?? [];
        setText("events-total", format.format(events.length));
        setText("events-selected", format.format(events.filter(item => isOutcome(item.outcome, "Selected")).length));
        setText("events-no-target", format.format(events.filter(item => isOutcome(item.outcome, "NoTarget")).length));
        setText("events-faulted", format.format(events.filter(item => isOutcome(item.outcome, "Faulted") || isOutcome(item.outcome, "Cancelled")).length));
        const filtered = events.filter(item => (!filter.profileId || item.profileId === filter.profileId) && (!outcome || item.outcome === outcome) && (!query || [item.candidateId, item.scope, item.strategy, item.profileId].some(value => String(value ?? "").toLocaleLowerCase().includes(query))));
        const list = byId("events-list");
        if (!filtered.length) return empty(list, "No events match the current filters.");
        list.innerHTML = filtered.map(item => {
            const outcomeClass = stateClass(item.outcome);
            const action = item.candidateId ? `selected ${escape(item.candidateId)}` : item.outcome === "NoTarget" ? "returned no target" : escape(item.outcome.toLocaleLowerCase());
            return `<li class="starling-event"><i class="starling-event-dot is-${outcomeClass}"></i><div class="starling-event-body"><strong>${action}</strong><span title="${escape(item.profileId)}">${escape(profileLabel(item.profileId))} · ${escape(item.scope)} · ${escape(strategyLabel(item.strategy))} · ${format.format(item.eligibleCandidateCount)} eligible</span></div><time datetime="${escape(item.at)}">${clock.format(new Date(item.at))}</time></li>`;
        }).join("");
    };

    const renderAlerts = source => {
        const alerts = [];
        source.profiles.forEach(profile => {
            if (profile.noTargetCount > 0) alerts.push({ level: "critical", profile: profile.profileId, title: "No target decisions", detail: `${format.format(profile.noTargetCount)} selection${profile.noTargetCount === 1 ? "" : "s"} had no eligible candidate.` });
            if (profile.faultedCount > 0) alerts.push({ level: "critical", profile: profile.profileId, title: "Faulted routing decisions", detail: `${format.format(profile.faultedCount)} selection${profile.faultedCount === 1 ? "" : "s"} did not complete.` });
        });
        candidates(source).forEach(row => {
            if (row.candidate.status === "stale") alerts.push({ level: "warning", profile: row.profile.profileId, title: `${row.candidate.id} is stale`, detail: `${row.scope.scope} no longer returns this candidate in its latest snapshot.` });
            if (row.candidate.status === "eligible" && row.candidate.load >= 8.5) alerts.push({ level: "warning", profile: row.profile.profileId, title: `${row.candidate.id} has high load`, detail: `${row.scope.scope} is currently evaluated at ${decimal.format(row.candidate.load)} load.` });
            if (row.candidate.status === "eligible" && row.candidate.errorRate >= .01) alerts.push({ level: "warning", profile: row.profile.profileId, title: `${row.candidate.id} has elevated errors`, detail: `${row.scope.scope} is currently evaluated at ${decimal.format(row.candidate.errorRate * 100)}% error rate.` });
        });
        alerts.sort((left, right) => left.level === right.level ? left.title.localeCompare(right.title) : left.level === "critical" ? -1 : 1);
        setText("alerts-open", format.format(alerts.length));
        setText("alerts-critical", format.format(alerts.filter(item => item.level === "critical").length));
        setText("alerts-warning", format.format(alerts.filter(item => item.level === "warning").length));
        setText("alerts-profiles", format.format(new Set(alerts.map(item => item.profile)).size));
        const list = byId("alerts-list");
        if (!alerts.length) return empty(list, "Everything is clear. No derived safeguards are open.");
        list.innerHTML = alerts.map(item => `<div class="starling-alert is-${item.level}"><i></i><div><strong>${escape(item.title)}</strong><span>${escape(profileLabel(item.profile))} · ${escape(item.detail)}</span></div><small>${escape(item.level)}</small></div>`).join("");
    };

    const render = source => {
        snapshot = source;
        updateConnection("Live", "z-status-success");
        updateRevision(source.revision);
        if (view === "traffic") renderTraffic(source);
        if (view === "candidates") renderCandidates(source);
        if (view === "events") renderEvents(source);
        if (view === "alerts") renderAlerts(source);
    };

    const rerender = () => snapshot && render(snapshot);
    if (view === "traffic") document.querySelectorAll("[data-traffic-range]").forEach(button => button.addEventListener("click", () => {
        filters.traffic.rangeSeconds = Number(button.dataset.trafficRange);
        rerender();
    }));
    if (view === "candidates") byId("candidates-state")?.addEventListener("change", rerender);
    if (view === "candidates") byId("candidates-search")?.addEventListener("input", rerender);
    if (view === "events") byId("events-outcome")?.addEventListener("change", rerender);
    if (view === "events") byId("events-search")?.addEventListener("input", rerender);

    const source = new EventSource("/api/balance-map/stream");
    source.addEventListener("balance-map", event => render(JSON.parse(event.data)));
    source.onopen = () => updateConnection("Live", "z-status-success");
    source.onerror = () => updateConnection("Reconnecting", "z-status-warning");
})();
