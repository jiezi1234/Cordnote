import React, { useEffect, useLayoutEffect, useRef, useState } from "react";
import { createRoot } from "react-dom/client";
import { Check, ChevronDown, FolderOpen, Inbox, Keyboard, RefreshCw, SlidersHorizontal, X } from "lucide-react";
import { Popover } from "@base-ui/react/popover";
import { Card } from "../vendor/coss/card";
import { Button } from "../vendor/coss/button";
import { Input } from "../vendor/coss/input";
import { Switch } from "../vendor/coss/switch";
import { selectTriggerVariants } from "../vendor/coss/select";
import { MediaLibraries, type MediaSnapshot, type Scope } from "./media";
import { TiltFrame } from "./TiltFrame";

type Value = string | boolean | number | null;
type Values = Record<string, Value>;
type Field = { id: string; label: string; help: string; kind: string; choices?: string[] };
type CapacityOption = { value: number; label: string };
type Group = { id: string; title: string; fields: Field[] };
type Configuration = { type: "init"; lang: string; browse: string; groups: Group[] };
type FormatCheck = { status: "checking" } | { status: "ready"; results: { name: string; available: boolean }[] } | { status: "error"; message: string };
type Message = Configuration | { type: "focus"; id: string } | { type: "draft"; version: number; values: Values }
  | { type: "info"; values: Values; capacityOptions?: CapacityOption[] } | ({ type: "library" } & MediaSnapshot)
  | { type: "chrome"; top: number; bottom: number }
  | { type: "image-formats"; state: FormatCheck }
  | { type: "shortcut-recording"; id: string; prompt: string; hint: string } | { type: "shortcut-recording"; id: null };
const host = window.chrome?.webview;
const dashboardRoot = document.getElementById("root")!;
const groupIcons = { sources: FolderOpen, collection: Inbox, shortcuts: Keyboard, appearance: SlidersHorizontal };
const labels: Record<string, [string, string]> = {
  sources: ["来源目录", "Folders"], collection: ["收集", "Collection"], shortcuts: ["快捷键与启动", "Shortcuts & startup"], appearance: ["外观", "Appearance"],
  screenshot: ["截图", "Screenshots"], video: ["录像", "Recordings"], extra0: ["额外目录 1", "Folder 1"], extra1: ["额外目录 2", "Folder 2"], extra2: ["额外目录 3", "Folder 3"],
  clipboard: ["收集剪贴板", "Collect clipboard"], popup: ["新项目时展开", "Open on capture"], full: ["全屏时收起", "Hide in full screen"],
  retention: ["保留历史", "Keep history"], storage: ["存储上限", "Storage limit"], capacity: ["晾衣绳容量", "Capacity"],
  shortcutEnabled: ["全局快捷键", "Global shortcuts"], showShortcut: ["展开", "Show"], hideShortcut: ["收起", "Hide"],
  clearShortcut: ["全部取下／挂回", "Toggle all"],
  shortcutStatus: ["注册状态", "Registration"], login: ["登录时启动", "Start at sign-in"],
  cardSize: ["卡片大小", "Card size"], protection: ["展开保护", "Stay open"], motion: ["减少动画", "Reduce motion"],
  sound: ["提示音", "Capture sound"], language: ["语言", "Language"], imageFormats: ["图片格式支持", "Image formats"],
};

function Settings() {
  const [config, setConfig] = useState<Configuration>();
  const [values, setValues] = useState<Values>({});
  const [capacityOptions, setCapacityOptions] = useState<CapacityOption[]>([]);
  const [formatCheck, setFormatCheck] = useState<FormatCheck>();
  const [media, setMedia] = useState<MediaSnapshot>({ shelf: [], history: [] });
  const [mediaScope, setMediaScope] = useState<Scope>("shelf");
  const [recording, setRecording] = useState<{ id: string; prompt: string; hint: string } | null>(null);
  const [entering, setEntering] = useState(true);
  const version = useRef(0);
  const panel = useRef<HTMLElement>(null);
  const configured = config !== undefined;
  useEffect(() => {
    const timer = window.setTimeout(() => setEntering(false), 700);
    return () => window.clearTimeout(timer);
  }, []);
  useEffect(() => {
    function receive(event: MessageEvent<Message>) {
      const message = event.data;
      switch (message.type) {
        case "chrome": dashboardRoot.style.paddingBlock = `${message.top}px ${message.bottom}px`; break;
        case "init": document.documentElement.lang = message.lang; setConfig(message); break;
        case "focus": {
          if (message.id === "history-search") setMediaScope("history");
          if (message.id === "shelf-stage") setMediaScope("shelf");
          const field = document.getElementById(message.id);
          const control = field?.closest(".field")?.querySelector<HTMLElement>('[role="switch"]') ?? field;
          control?.focus({ preventScroll: true });
          break;
        }
        case "library": setMedia({ shelf: message.shelf, history: message.history }); break;
        case "image-formats": setFormatCheck(message.state); break;
        case "shortcut-recording": setRecording(message.id === null ? null : message); break;
        case "draft": version.current = message.version; setValues(current => ({ ...current, ...message.values })); break;
        case "info":
          setValues(current => ({ ...current, ...message.values }));
          if (message.capacityOptions) setCapacityOptions(message.capacityOptions);
          break;
      }
    }
    host?.addEventListener("message", receive);
    host?.postMessage({ type: "ready" });
    return () => host?.removeEventListener("message", receive);
  }, []);

  useLayoutEffect(() => {
    const content = panel.current;
    if (!content || !configured) return;
    const observer = new ResizeObserver(([entry]) => {
      const { width, height } = entry.contentRect;
      const scale = Math.min(1, width / 790, height / 440);
      if (scale <= 0) return;
      content.style.zoom = String(scale);
      content.style.width = Math.floor(width / scale) + "px";
      content.style.height = Math.floor(height / scale) + "px";
    });
    observer.observe(dashboardRoot);
    return () => observer.disconnect();
  }, [configured]);

  useEffect(() => {
    if (!configured) return;
    host?.postMessage({ type: "mounted" });
    const keydown = (event: KeyboardEvent) => {
      if (!event.defaultPrevented && !event.repeat && !event.isComposing && event.key === "Escape" && !document.querySelector('[role="menu"], [data-image-format-popup]'))
        host?.postMessage({ type: "hide" });
    };
    window.addEventListener("keydown", keydown);
    return () => window.removeEventListener("keydown", keydown);
  }, [configured]);

  if (!config) return null;
  const en = config.lang === "en";
  const t = (zh: string, english: string) => en ? english : zh;
  const label = (f: Field | Group) => labels[f.id]?.[en ? 1 : 0] ?? ("label" in f ? f.label : f.title);
  const activate = (id: string) => host?.postMessage({ type: "activate", version: version.current, id });
  function edit(id: string, value: Value) {
    setValues(current => ({ ...current, [id]: value }));
    host?.postMessage({ type: "edit", version: version.current, id, value });
  }
  function checkFormats() {
    setFormatCheck({ status: "checking" });
    host?.postMessage({ type: "check-image-formats" });
  }
  function choiceText(id: string, original: string, index: number) {
    if (id === "retention") return [t("永久", "Forever"), t("7 天", "7 days"), t("30 天", "30 days")][index] ?? original;
    if (id === "cardSize") return ["80%", "100%", "120%"][index] ?? original;
    return id === "protection" ? original.split(/[（(]/)[0].trim() : original;
  }
  function field(f: Field) {
    if (f.id === "retry") return null;
    const value = values[f.id];
    const help = f.id === "capacity" && values.capacityHelp ? values.capacityHelp + "\n" + f.help : f.help || f.label;
    const common = { id: f.id, title: help, "aria-description": help };
    let control: React.ReactNode;
    if (f.id === "imageFormats") control = <Popover.Root onOpenChange={open => { if (open && !formatCheck) checkFormats(); }}>
      <Popover.Trigger render={<Button id={f.id} variant="outline" size="xs" aria-labelledby={f.id + "-label"} />}>
        {t("查看", "View")}
      </Popover.Trigger>
      <Popover.Portal>
        <Popover.Positioner side="top" align="end" sideOffset={8} className="image-format-position">
          <Popover.Popup data-image-format-popup className="image-format-popup">
            <div className="image-format-header">
              <Popover.Title>{label(f)}</Popover.Title>
              <Popover.Close render={<Button variant="ghost" size="icon-xs" aria-label={t("关闭", "Close")} />}><X /></Popover.Close>
            </div>
            <Popover.Description>{t("使用 Windows 图像组件读取内置样本。", "Checks built-in samples with Windows image components.")}</Popover.Description>
            <div className="image-format-status" role="status" aria-live="polite">
              {formatCheck?.status === "ready"
                ? <ul className="image-format-results">{formatCheck.results.map(result =>
                    <li key={result.name} data-format-result><span>{result.name}</span>
                      <span>{result.available ? t("可读取", "Readable") : t("样本无法读取", "Sample unreadable")}</span>
                    </li>)}</ul>
                : <p>{formatCheck?.status === "error" ? formatCheck.message : t("正在检测…", "Checking…")}</p>}
            </div>
            <Button type="button" variant="outline" size="xs" disabled={formatCheck?.status === "checking"} onClick={checkFormats}>
              <RefreshCw />{t("重新检测", "Check again")}
            </Button>
          </Popover.Popup>
        </Popover.Positioner>
      </Popover.Portal>
    </Popover.Root>;
    else if (f.kind === "switch") control = <Switch {...common} checked={value === true} onCheckedChange={v => edit(f.id, v)} />;
    else if (f.kind === "shortcut") {
      const current = String(value || t("未设置", "Not set"));
      const capture = recording?.id === f.id ? recording : null;
      const cancel = () => host?.postMessage({ type: "shortcut-cancel", id: f.id });
      control = <Button {...common} className="shortcut-recorder" variant="outline" size="xs"
        disabled={!values.shortcutEnabled} aria-label={f.label + " · " + (capture?.prompt ?? current)}
        aria-pressed={capture !== null} aria-description={capture?.hint ?? help} title={capture?.hint ?? current + "\n" + help}
        onClick={event => {
          event.currentTarget.focus();
          if (capture) cancel(); else activate(f.id);
        }}
        onBlur={cancel}
        onKeyDown={event => {
          if (!capture || event.key === "Tab" && !event.ctrlKey && !event.altKey && !event.metaKey) return;
          event.preventDefault();
          if (event.repeat || ["Control", "Alt", "AltGraph", "Shift", "Meta"].includes(event.key)) return;
          const digit = /^Digit([0-9])$/.exec(event.code);
          const key = digit ? digit[1] : event.code.startsWith("Numpad") ? event.code
            : event.key === "ArrowUp" ? "Up" : event.key === "ArrowDown" ? "Down" : event.key;
          const modifiers = (event.altKey ? 1 : 0) | (event.ctrlKey ? 2 : 0) | (event.shiftKey ? 4 : 0) | (event.metaKey ? 8 : 0);
          host?.postMessage({ type: "shortcut-key", id: f.id, key, modifiers });
        }}><span>{capture?.prompt ?? current}</span>{!capture && <Keyboard aria-hidden="true" />}</Button>;
    }
    else if (f.kind === "choice") control = <div className="choice">
      <select {...common} className={selectTriggerVariants()} value={String(value ?? -1)} onChange={event => edit(f.id, Number(event.target.value))}>
        {(value == null || value === -1) && <option value="-1" />}
        {f.id === "capacity"
          ? capacityOptions.map(option => <option key={option.value} value={option.value}>{option.label}</option>)
          : f.choices?.map((name, index) => <option value={index} key={index}>{choiceText(f.id, name, index)}</option>)}
      </select><ChevronDown aria-hidden="true" /></div>;
    else if (f.id === "shortcutStatus") {
      const state = values.shortcutState;
      const summary = state === "off" ? t("已关闭", "Off") : state === "failed" ? t("注册失败", "Conflict") : "—";
      const retry = t("重新注册快捷键", "Retry shortcut registration");
      control = <div className="registration"><output id={f.id} title={String(value ?? "")} aria-label={String(value ?? "")}>{state === "registered" ? <Check size={15} aria-hidden="true" /> : summary}</output>
        <Button size="icon-xs" variant="ghost" id="retry" title={retry} aria-label={retry} onClick={() => activate("retry")}><RefreshCw /></Button></div>;
    } else {
      const folder = f.kind === "folder";
      control = <div className={folder ? "input-wrap folder-input" : "input-wrap"}>
        <Input {...common} nativeInput autoComplete="off" spellCheck={false} value={String(value ?? "")}
          title={folder && value ? String(value) + "\n" + help : help}
          onChange={event => edit(f.id, event.target.value)} />
        {folder && <Button variant="ghost" size="icon-xs" title={f.label + " · " + config!.browse} aria-label={f.label + " · " + config!.browse} onClick={() => activate(f.id)}><FolderOpen /></Button>}
      </div>;
    }
    return <div key={f.id} className={"field field-" + f.kind} data-field={f.id}>
      <label id={f.id === "imageFormats" ? f.id + "-label" : undefined} htmlFor={f.id} title={help}>{label(f)}</label>{control}
    </div>;
  }
  return <main ref={panel} data-reduce-motion={typeof values.motion === "boolean" ? values.motion : undefined}
    data-entering={entering && values.motion === false ? "true" : undefined}>
    <span className="sr-only" role="status">{recording?.prompt} {recording?.hint}</span>
    <MediaLibraries media={media} scope={mediaScope} onScopeChange={setMediaScope} lang={config.lang} reduceMotion={values.motion === true}
      send={(scope, id, action) => host?.postMessage({ type: "media", scope, id, action })} />
    <div className="settings-sheet">{config.groups.map(group => {
      const Icon = groupIcons[group.id as keyof typeof groupIcons];
      return <TiltFrame key={group.id} enabled={values.motion === false}>
        <Card className="settings-group" render={<section id={group.id} aria-labelledby={group.id + "-title"} />}>
          <h2 id={group.id + "-title"}>{Icon && <Icon aria-hidden="true" />}{label(group)}</h2>
          <div className="fields">{group.fields.map(field)}</div>
        </Card>
      </TiltFrame>;
    })}</div>
  </main>;
}
createRoot(dashboardRoot).render(<>
  <svg className="absolute" width="0" height="0" aria-hidden="true">
    <filter id="golden-forest-leaves" x="0" y="0" width="100%" height="100%" colorInterpolationFilters="sRGB">
      {/* Use the green-over-red difference to select foliage without changing the original alpha. */}
      <feColorMatrix in="SourceGraphic" result="foliage" values="
         0  0  0  0  0
         0  0  0  0  0
         0  0  0  0  0
       -14 14  0  0  0" />
      <feColorMatrix in="SourceGraphic" result="gold" values="
        .12 1    .02 0 .015
        .08 .90  .01 0 .025
        .18 .31  .27 0 .020
         0   0    0  1  0" />
      <feComposite in="gold" in2="foliage" operator="in" result="leaves" />
      <feComposite in="SourceGraphic" in2="foliage" operator="out" result="trunks" />
      <feComposite in="trunks" in2="leaves" operator="arithmetic" k2="1" k3="1" />
    </filter>
  </svg>
  <Settings />
</>);
