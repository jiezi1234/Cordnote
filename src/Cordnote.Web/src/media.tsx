import React, { useEffect, useLayoutEffect, useMemo, useRef, useState } from "react";
import { flushSync } from "react-dom";
import { Archive, ArchiveRestore, Copy, Ellipsis, Eye, FileQuestionMark, FileText, Film, FolderOpen,
  Image as ImageIcon, Search, Trash2, Unlink, Upload } from "lucide-react";
import { Menu } from "@base-ui/react/menu";
import { Button } from "../vendor/coss/button";
import { Card } from "../vendor/coss/card";
import { Input } from "../vendor/coss/input";
import { CoverflowCarousel } from "../vendor/ruixen/CoverflowCarousel";
import { TiltFrame } from "./TiltFrame";

type Slide = { id: string; title: string; path: string; kind: "image" | "video" | "text"; missing: boolean; detail: string; src: string | null; archivedAt: number | null; textVersion?: string };
export type MediaSnapshot = { shelf: Slide[]; history: Slide[] };
export type Scope = keyof MediaSnapshot;
type Command = "preview" | "copy" | "restore" | "export" | "reveal" | "archive" | "archiveAll" | "forget" | "recycle";
type Translate = (zh: string, en: string) => string;

function TextCover({ slide, t }: { slide: Slide; t: Translate }) {
  const [text, setText] = useState<string | null>();
  useEffect(() => {
    const host = window.chrome?.webview;
    const receive = (event: MessageEvent) => {
      const message = event.data;
      if (message.type === "text-preview" && message.id === slide.id && message.version === slide.textVersion)
        setText(message.text);
    };
    host?.addEventListener("message", receive);
    host?.postMessage({ type: "text-preview", id: slide.id, version: slide.textVersion });
    return () => host?.removeEventListener("message", receive);
  }, [slide.id, slide.textVersion]);
  return <div className="file-cover note-cover"><p>{text ?? (text === null ? t("无法读取文字", "Text unavailable") : slide.title)}</p></div>;
}

function Cover({ slide, t, thumbnail = false }: { slide: Slide; t: Translate; thumbnail?: boolean }) {
  const [failed, fail] = useState<string | null>(null);
  if (slide.kind === "text" && !slide.missing && !thumbnail) return <TextCover key={slide.textVersion} slide={slide} t={t} />;
  if (slide.src && slide.src !== failed) return <img src={slide.src} alt={thumbnail ? "" : slide.title} loading={thumbnail ? "lazy" : undefined}
    draggable={false} onError={() => fail(slide.src)} />;
  const Icon = slide.missing ? FileQuestionMark : slide.kind === "text" ? FileText : slide.kind === "video" ? Film : ImageIcon;
  if (thumbnail) return <Icon size={18} />;
  const unreadable = !slide.missing && slide.kind === "image" && slide.src !== null && slide.src === failed;
  const label = slide.missing ? t("文件失效", "File missing") : slide.kind === "text" ? t("文字", "Text")
    : unreadable ? t("无法预览图片", "Image preview unavailable") : t("无预览", "No preview");
  const formatHelp = unreadable && /\.(webp|heic|heif)$/i.test(slide.path);
  return <div className="file-cover"><Icon strokeWidth={1.25} /><span>{label}</span>
    {formatHelp && <small>{t("可在外观设置查看图片格式支持", "Check Image formats in Appearance")}</small>}
  </div>;
}

function Actions({ scope, slide, t, run }: { scope: Scope; slide: Slide; t: Translate; run: (command: Command) => void }) {
  const shelf = scope === "shelf";
  const preview = slide.kind === "image" ? t("查看与编辑图片", "View and edit image") : t("预览", "Preview");
  const entries = [
    { action: "export", title: t("导出文件", "Export file"), Icon: Upload, show: !slide.missing },
    { action: "reveal", title: t("打开所在文件夹", "Show in folder"), Icon: FolderOpen, show: !slide.missing },
    { action: "archive", title: t("取下到历史", "Move to history"), Icon: Archive, show: shelf },
    { action: "archiveAll", title: t("全部取下", "Move all to history"), Icon: Archive, show: shelf },
    { action: "forget", title: t("移除记录", "Remove record"), Icon: Unlink, show: !shelf },
    { action: "recycle", title: t("移到回收站", "Move to Recycle Bin"), Icon: Trash2, show: !shelf && !slide.missing },
  ] as const;
  return <div className="media-actions">
    {!shelf && <Button size="sm" variant="outline" data-action="restore" onClick={() => run("restore")}><ArchiveRestore />{t("重新挂上", "Restore")}</Button>}
    <Button size="sm" variant="outline" data-action="copy" disabled={slide.missing} onClick={() => run("copy")}><Copy />{t("复制", "Copy")}</Button>
    <Button size="icon-sm" variant="ghost" data-action="preview" title={preview} aria-label={preview} disabled={slide.missing} onClick={() => run("preview")}><Eye /></Button>
    <Menu.Root modal={false}>
      <Menu.Trigger render={<Button className="media-more" size="icon-sm" variant="ghost" title={t("更多操作", "More actions")} aria-label={t("更多操作", "More actions")} />}><Ellipsis /></Menu.Trigger>
      <Menu.Portal><Menu.Positioner side="bottom" align="end" sideOffset={4} className="menu-position">
        <Menu.Popup className="action-menu">
          {entries.filter(entry => entry.show).map(({ action, title, Icon }) =>
            <Menu.Item key={action} data-action={action} onClick={() => run(action)}><Icon size={15} />{title}</Menu.Item>)}
        </Menu.Popup>
      </Menu.Positioner></Menu.Portal>
    </Menu.Root>
  </div>;
}

type Send = (scope: Scope, id: string, action: Command) => void;

function Caption({ scope, slide, index, count, t, send }: { scope: Scope; slide: Slide; index: number; count: number; t: Translate; send: Send }) {
  return <div className="caption" data-selected={slide.id}>
    <div className="caption-text" aria-live="polite" aria-atomic="true" title={[slide.path, slide.detail].filter(Boolean).join("\n")}>
      <span className="file-title">{slide.title}</span><span className="counter">{index + 1} / {count}</span>
    </div>
    <Actions key={slide.id} scope={scope} slide={slide} t={t} run={action => send(scope, slide.id, action)} />
  </div>;
}

const optionId = (id: string) => "media-entry-" + id;

function MediaIndex({ slides, scope, onScopeChange, selectedIndex, onSelect, query, onQueryChange, lang, t, onOpen }: {
  slides: Slide[]; scope: Scope; onScopeChange: (scope: Scope) => void;
  selectedIndex: number; onSelect: (id: string) => void;
  query: string; onQueryChange: (query: string) => void;
  lang: string; t: Translate; onOpen: (slide: Slide) => void;
}) {
  const list = useRef<HTMLDivElement>(null);
  const selectedId = slides[selectedIndex]?.id;
  const dates = useMemo(() => new Intl.DateTimeFormat(lang, { dateStyle: "short", timeStyle: "short" }), [lang]);
  const labels = { shelf: t("当前晾衣绳", "On clothesline"), history: t("本地历史", "Local history") };
  const otherScope = scope === "history" ? "shelf" : "history";
  const switchLabel = scope === "history" ? t("切换到当前晾衣绳", "Switch to clothesline") : t("切换到本地历史", "Switch to local history");
  const kinds = { image: t("图片", "Image"), text: t("文字", "Text"), video: t("录像", "Video") };
  const filtering = query.trim().length > 0;
  const EmptyIcon = filtering ? Search : scope === "shelf" ? ImageIcon : Archive;

  function describeEntry(slide: Slide) {
    const kind = kinds[slide.kind];
    const missing = slide.missing ? t("文件失效", "File missing") : null;
    if (scope === "shelf") return missing ?? kind;
    const detail = missing ?? (slide.archivedAt != null ? dates.format(slide.archivedAt) : null);
    return detail ? kind + " · " + detail : kind;
  }

  useLayoutEffect(() => {
    if (list.current) list.current.scrollTop = 0;
  }, [scope, query]);

  useLayoutEffect(() => {
    if (selectedId) document.getElementById(optionId(selectedId))?.scrollIntoView({ block: "nearest" });
  }, [scope, query, selectedId]);

  function followScroll(event: React.UIEvent<HTMLDivElement>) {
    if (!selectedId) return;
    const viewport = event.currentTarget;
    const bounds = viewport.getBoundingClientRect();
    const selected = document.getElementById(optionId(selectedId))?.getBoundingClientRect();
    if (!selected || (selected.bottom > bounds.top && selected.top < bounds.bottom)) return;

    // Keep the clicked item selected while it is visible. Once it scrolls away,
    // follow the row nearest the center of the visible list.
    const row = document.elementFromPoint(bounds.left + bounds.width / 2, bounds.top + bounds.height / 2)
      ?.closest<HTMLElement>("[data-media-id]");
    if (row?.dataset.mediaId && viewport.contains(row)) onSelect(row.dataset.mediaId);
  }
  return <Card className="library" render={<section aria-label={t("素材列表", "Media list")} data-library="browser" />}>
    <header className="library-header">
      <h2 id="media-scope-title">
        {(["shelf", "history"] as const).map(itemScope =>
          <span key={itemScope} aria-hidden={scope !== itemScope}>{labels[itemScope]}</span>)}
      </h2>
      <Button type="button" size="xs" variant="outline" className="media-scope-switch" data-scope={otherScope}
        aria-label={switchLabel} title={switchLabel} onClick={() => onScopeChange(otherScope)}>{t("切换", "Switch")}</Button>
      <div className="search-box"><Search size={14} aria-hidden="true" />
        <Input nativeInput type="search" id="history-search"
          aria-label={scope === "shelf" ? t("搜索当前晾衣绳", "Search clothesline") : t("搜索历史", "Search history")}
          placeholder={t("搜索", "Search")} value={query} onChange={event => onQueryChange(event.target.value)} />
      </div>
    </header>
    <div id="media-list" className="media-list" role="listbox" tabIndex={0} ref={list} aria-labelledby="media-scope-title"
      aria-activedescendant={selectedId && optionId(selectedId)} onScroll={followScroll} onKeyDown={event => {
        if (!selectedId) return;
        if (event.key === "Enter") { event.preventDefault(); onOpen(slides[selectedIndex]); return; }
        const destinations: Partial<Record<string, number>> = {
          ArrowUp: selectedIndex - 1, ArrowDown: selectedIndex + 1, Home: 0, End: slides.length - 1
        };
        const next = destinations[event.key];
        if (next === undefined) return;
        event.preventDefault();
        onSelect(slides[Math.min(slides.length - 1, Math.max(0, next))].id);
      }}>
      {slides.map(slide => <div className="media-entry" key={slide.id} id={optionId(slide.id)} role="option" data-media-id={slide.id}
        aria-selected={slide.id === selectedId} title={slide.detail || slide.title}
        onClick={() => { onSelect(slide.id); list.current?.focus({ preventScroll: true }); }}
        onDoubleClick={() => onOpen(slide)}>
        <div className="media-thumb" aria-hidden="true"><Cover slide={slide} t={t} thumbnail /></div>
        <div className="media-item-text">
          <span className="file-title">{slide.title}</span>
          <span className="media-meta">{describeEntry(slide)}</span>
        </div>
      </div>)}
      {slides.length === 0 && <div className="gallery-empty"><EmptyIcon size={15} aria-hidden="true" />
        <p>{filtering ? t("无匹配记录", "No matches") : scope === "shelf" ? t("暂无项目", "No items") : t("暂无记录", "No history")}</p></div>}
    </div>
  </Card>;
}

export function MediaLibraries({ media, scope, onScopeChange, lang, reduceMotion, send }: {
  media: MediaSnapshot; scope: Scope; onScopeChange: (scope: Scope) => void; lang: string; reduceMotion: boolean; send: Send;
}) {
  const [queries, setQueries] = useState({ shelf: "", history: "" });
  const [selectedIds, setSelectedIds] = useState<Partial<Record<Scope, string>>>({});
  const t: Translate = (zh, en) => lang === "en" || lang.startsWith("en-") ? en : zh;
  const title = scope === "shelf" ? t("晾衣绳", "Clothesline") : t("本地历史", "Local history");
  const entries = media[scope];
  const query = queries[scope];
  const filter = query.trim().toLocaleLowerCase(lang);
  const slides = useMemo(() => filter
    ? entries.filter(entry => entry.title.toLocaleLowerCase(lang).includes(filter) || entry.path.toLocaleLowerCase(lang).includes(filter))
    : entries, [entries, filter, lang]);
  const selectedIndex = Math.max(0, slides.findIndex(slide => slide.id === selectedIds[scope]));
  const selected = slides[selectedIndex];
  function select(id: string) {
    setSelectedIds(current => current[scope] === id ? current : { ...current, [scope]: id });
  }
  function open(slide: Slide) {
    if (!slide.missing) send(scope, slide.id, "preview");
  }
  function switchScope(nextScope: Scope) {
    if (reduceMotion || window.matchMedia("(prefers-reduced-motion: reduce)").matches || !document.startViewTransition) {
      onScopeChange(nextScope);
      return;
    }
    document.startViewTransition(() => flushSync(() => onScopeChange(nextScope)));
  }
  return <div className="libraries">
    <TiltFrame enabled={!reduceMotion}>
      <Card className="library" render={<section aria-labelledby="shelf-title" data-library="shelf" data-media-scope={scope} />}>
        <header className="library-header"><h2 id="shelf-title">{title}</h2>
          <span className="library-count">{t(slides.length + " 个项目", slides.length === 1 ? "1 item" : slides.length + " items")}</span>
        </header>
        <CoverflowCarousel slides={slides} id="shelf-stage" label={title} previous={t("上一项", "Previous item")} next={t("下一项", "Next item")}
          reduceMotion={reduceMotion} selectedId={selected?.id} onSelect={select} renderCover={slide => <Cover slide={slide} t={t} />}
          empty={<div className="gallery-empty">
            <ImageIcon size={17} aria-hidden="true" />
            <p>{filter ? t("无匹配记录", "No matches") : scope === "shelf" ? t("暂无项目", "No items") : t("暂无记录", "No history")}</p>
          </div>}
          onOpen={open} onShortcut={(event, slide) => {
            if (scope !== "shelf") return;
            if (event.key === "Delete" && !event.ctrlKey && !event.altKey && !event.shiftKey) { event.preventDefault(); send(scope, slide.id, "archive"); }
            if (event.ctrlKey && event.key.toLowerCase() === "c" && !slide.missing) { event.preventDefault(); send(scope, slide.id, "copy"); }
          }} />
        {selected ? <Caption scope={scope} slide={selected} index={selectedIndex} count={slides.length} t={t} send={send} />
          : <div className="caption" aria-hidden="true" />}
      </Card>
    </TiltFrame>
    <TiltFrame enabled={!reduceMotion}>
      <MediaIndex slides={slides} scope={scope} onScopeChange={switchScope} selectedIndex={selectedIndex} onSelect={select}
        query={query} onQueryChange={next => setQueries(current => ({ ...current, [scope]: next }))} lang={lang} t={t} onOpen={open} />
    </TiltFrame>
  </div>;
}
