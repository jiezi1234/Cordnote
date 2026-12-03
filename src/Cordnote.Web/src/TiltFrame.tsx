import type { PointerEvent, ReactNode } from "react";

function trackPointer(event: PointerEvent<HTMLDivElement>) {
  if (event.pointerType !== "mouse" || event.buttons !== 0) return;
  const frame = event.currentTarget;
  const bounds = frame.getBoundingClientRect();
  if (!bounds.width || !bounds.height) return;
  const clamp = (value: number) => Math.max(-1, Math.min(1, value));
  frame.style.setProperty("--card-pointer-x", String(clamp((event.clientX - bounds.left) / bounds.width * 2 - 1)));
  frame.style.setProperty("--card-pointer-y", String(clamp((event.clientY - bounds.top) / bounds.height * 2 - 1)));
  frame.dataset.tilting = "true";
}

function resetTilt(event: PointerEvent<HTMLDivElement>) {
  delete event.currentTarget.dataset.tilting;
}

export function TiltFrame({ enabled, children }: { enabled: boolean; children: ReactNode }) {
  return <div className="tilt-frame" onPointerMove={enabled ? trackPointer : undefined}
    onPointerLeave={resetTilt} onPointerCancel={resetTilt}>
    {children}
  </div>;
}
