import React, { useEffect, useRef, useState } from "react";
import { createRoot } from "react-dom/client";
import GithubCard from "../vendor/GreatUI/GithubCard";
import DonationCard from "./DonationCard";

declare const __AVATAR__: string;
declare const __DONATE_QR__: string;
declare global { interface Window {
  chrome?: { webview?: {
    postMessage(message: unknown): void;
    addEventListener(type: string, handler: (event: MessageEvent) => void): void;
    removeEventListener(type: string, handler: (event: MessageEvent) => void): void;
  } };
  cordnoteLabel?: string;
  cordnoteMode?: "github" | "donate";
} }

const mode = window.cordnoteMode === "donate" || new URLSearchParams(window.location.search).get("mode") === "donate" ? "donate" : "github";
const githubUsername = "jiezi1234";
const contributionRefreshIntervalMs = 60_000;
type Contribution = { date: string; count: number; level: number };

function App() {
  const container = useRef<HTMLDivElement>(null);
  const [open, setOpen] = useState(false);
  const [contributions, setContributions] = useState<Contribution[]>([]);
  const year = new Date().getFullYear();
  const totalContributions = contributions.reduce((sum, day) => day.date.startsWith(`${year}-`) ? sum + day.count : sum, 0);
  const post = (message: unknown) => window.chrome?.webview?.postMessage(message);
  useEffect(() => {
    let pendingRefresh: AbortController | undefined;
    let lastRefreshStarted: number | undefined;
    let cardOpen = false;
    const refreshContributions = async () => {
      if (mode !== "github") return;
      pendingRefresh?.abort();
      const request = new AbortController();
      pendingRefresh = request;
      lastRefreshStarted = performance.now();
      try {
        const response = await fetch(`https://github-contributions-api.jogruber.de/v4/${githubUsername}`, {
          cache: "no-store", signal: request.signal,
        });
        if (!response.ok) return;
        const data = await response.json() as { contributions?: Contribution[] };
        if (!request.signal.aborted && Array.isArray(data.contributions)
          && data.contributions.every(day => day && typeof day.date === "string" && Number.isFinite(day.count) && Number.isFinite(day.level))) {
          setContributions(data.contributions);
        }
      } catch { /* Keep the last successfully loaded contribution history. */ }
      finally { if (pendingRefresh === request) pendingRefresh = undefined; }
    };
    const onMessage = (event: MessageEvent) => {
      const message = event.data as { type?: string; open?: boolean; x?: number; y?: number } | undefined;
      if (message?.type === "refresh-contributions") {
        void refreshContributions();
        return;
      }
      if (message?.type === "card-open") {
        const opening = message.open === true;
        if (opening && !cardOpen && lastRefreshStarted !== undefined
          && performance.now() - lastRefreshStarted >= contributionRefreshIntervalMs) void refreshContributions();
        cardOpen = opening;
        setOpen(opening);
        return;
      }
      if (message?.type !== "card-pointer") return;
      const card = document.querySelector<HTMLElement>(".cordnote-card");
      if (!card) return;
      const rect = card.getBoundingClientRect();
      const x = Math.max(-1, Math.min(1, message.x ?? 0));
      const y = Math.max(-1, Math.min(1, message.y ?? 0));
      card.dispatchEvent(new MouseEvent("mousemove", {
        bubbles: true,
        clientX: rect.left + ((x + 1) * rect.width) / 2,
        clientY: rect.top + ((y + 1) * rect.height) / 2,
      }));
    };
    window.chrome?.webview?.addEventListener("message", onMessage);
    if (!window.chrome?.webview) void refreshContributions();
    const measureTimer = setTimeout(() => {
      const card = document.querySelector<HTMLElement>(".cordnote-card");
      if (card) {
        const parent = card.offsetParent as HTMLElement | null;
        post({
          type: "card-bounds",
          left: (parent?.offsetLeft ?? 0) + card.offsetLeft,
          top: (parent?.offsetTop ?? 0) + card.offsetTop,
          width: card.offsetWidth,
          height: card.offsetHeight,
        });
        if (mode === "github") {
          card.addEventListener("click", (event) => {
            event.preventDefault(); event.stopPropagation(); post({ type: "open-profile" });
          });
        }
      }
      post({ type: "ready" });
    }, 600);
    return () => {
      pendingRefresh?.abort();
      clearTimeout(measureTimer);
      window.chrome?.webview?.removeEventListener("message", onMessage);
    };
  }, []);
  return <div id="github-host" ref={container}>
    {mode === "donate"
      ? <DonationCard image={__DONATE_QR__} popoverClassName="cordnote-card" open={open} />
      : <GithubCard username={githubUsername} name={githubUsername} avatarUrl={__AVATAR__}
        text={window.cordnoteLabel || "Follow me on"} linkText="GitHub" year={year}
        contributionsData={contributions} totalContributions={totalContributions}
        themeScheme="blue" className="github-component" labelClassName="cordnote-hide" linkClassName="cordnote-hide" popoverClassName="cordnote-card" maxDays={56} open={open} />}
  </div>;
}
createRoot(document.getElementById("root")!).render(<App />);
