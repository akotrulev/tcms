/**
 * Authored Markdown: headings, lists, links, code and tables, with the owner's files where the text
 * names them.
 *
 * This and the server's `MarkdownReferences` are the only readers of `attachment:<id>`. There is no
 * `rehype-raw`, so HTML somebody typed is text, and {@link safeUrl} drops every address that is not a
 * stored file, a web page or a mail address.
 */
import { createContext, use, useMemo, type ReactNode } from 'react';
import ReactMarkdown, { type Components, type ExtraProps } from 'react-markdown';
import remarkGfm from 'remark-gfm';
import type { Attachment } from '../api/types';
import { ATTACHMENT_SCHEME } from '../lib/attachments';
import { AttachmentView, FileCard, type FileActions } from './AttachmentView';

const Files = createContext<{ attachments: Attachment[]; actions?: FileActions }>({
  attachments: [],
});

const PLUGINS = [remarkGfm];

function safeUrl(url: string): string {
  return /^(attachment:|https?:|mailto:)/i.test(url) ? url : '';
}

type MarkdownNode = NonNullable<ExtraProps['node']>;

/** Whether an element will hold a file's block, which a `<p>` may not contain. */
function holdsFile(node: MarkdownNode): boolean {
  return node.children.some(
    (child) =>
      child.type === 'element' &&
      (child.tagName === 'img' ||
        String(child.properties.href ?? '').startsWith(ATTACHMENT_SCHEME) ||
        holdsFile(child)),
  );
}

/** A file the text names that the owner does not list: removed, or never the owner's to show. */
function StoredFile({ url, alt, asCard }: { url: string; alt: string; asCard?: boolean }) {
  const { attachments, actions } = use(Files);
  const id = url.slice(ATTACHMENT_SCHEME.length);
  const attachment = attachments.find((file) => file.id === id);

  if (!attachment) {
    return (
      <span data-testid="Markdown.FileRemoved" className="text-ink-4 italic">
        File removed
      </span>
    );
  }
  return asCard ? (
    <FileCard attachment={attachment} actions={actions} />
  ) : (
    <AttachmentView attachment={attachment} alt={alt || attachment.filename} actions={actions} />
  );
}

function OutsideLink({ href, children }: { href: string; children: ReactNode }) {
  return (
    <a href={href} rel="noopener noreferrer">
      {children}
    </a>
  );
}

function Link({ href, children, node }: React.ComponentProps<'a'> & ExtraProps) {
  if (!href) return <span>{children}</span>;
  if (href.startsWith(ATTACHMENT_SCHEME)) return <StoredFile url={href} alt="" asCard />;
  // A picture inside a link would put its own buttons inside the anchor, so the link follows it.
  if (node && holdsFile(node)) {
    return (
      <>
        {children} <OutsideLink href={href}>{href}</OutsideLink>
      </>
    );
  }
  return <OutsideLink href={href}>{children}</OutsideLink>;
}

/** A picture from anywhere else is offered, never requested. */
function Picture({ src, alt }: React.ComponentProps<'img'>) {
  if (typeof src !== 'string' || src === '') return <span>{alt}</span>;
  if (src.startsWith(ATTACHMENT_SCHEME)) return <StoredFile url={src} alt={alt ?? ''} />;
  return <OutsideLink href={src}>{alt || src}</OutsideLink>;
}

function Paragraph({ children, node }: React.ComponentProps<'p'> & ExtraProps) {
  return node && holdsFile(node) ? <div>{children}</div> : <p className="m-0">{children}</p>;
}

/*
  Headings start at the third level: the page owns the first and the panel around this text the
  second, so a `#` typed into a description must not compete with either.
*/
const COMPONENTS: Components = {
  a: Link,
  img: Picture,
  p: Paragraph,
  h1: ({ children }) => <h3 className="m-0 text-[15px] font-semibold text-ink">{children}</h3>,
  h2: ({ children }) => <h4 className="m-0 text-[14px] font-semibold text-ink">{children}</h4>,
  h3: ({ children }) => <h5 className="m-0 text-[13px] font-semibold text-ink">{children}</h5>,
  h4: ({ children }) => <h6 className="m-0 text-[13px] font-semibold text-ink">{children}</h6>,
  h5: ({ children }) => <h6 className="m-0 text-[13px] font-semibold text-ink">{children}</h6>,
  h6: ({ children }) => <h6 className="m-0 text-[13px] font-semibold text-ink">{children}</h6>,
  table: ({ children }) => (
    <div className="overflow-x-auto">
      <table className="border-collapse">{children}</table>
    </div>
  ),
};

const PROSE =
  'flex flex-col gap-2 text-[13px] leading-[1.6] break-words text-ink-2 '
  + '[&_a]:text-steel [&_a]:underline [&_ul]:m-0 [&_ul]:list-disc [&_ul]:pl-5 '
  + '[&_ol]:m-0 [&_ol]:list-decimal [&_ol]:pl-5 [&_code]:rounded [&_code]:bg-wash-2 [&_code]:px-1 '
  + '[&_code]:font-mono [&_code]:text-[12px] [&_pre]:m-0 [&_pre]:overflow-x-auto [&_pre]:rounded-lg '
  + '[&_pre]:border [&_pre]:border-line [&_pre]:p-3 [&_pre_code]:bg-transparent [&_pre_code]:p-0 '
  + '[&_blockquote]:m-0 [&_blockquote]:border-l-2 [&_blockquote]:border-line [&_blockquote]:pl-3 '
  + '[&_th]:border [&_th]:border-line [&_th]:px-2 [&_th]:py-1 [&_th]:text-left '
  + '[&_td]:border [&_td]:border-line [&_td]:px-2 [&_td]:py-1';

export function MarkdownText({
  text,
  attachments,
  actions,
}: {
  text: string;
  /** The files of the text's owner: an id outside this list is not shown. */
  attachments: Attachment[];
  actions?: FileActions;
}) {
  const files = useMemo(() => ({ attachments, actions }), [attachments, actions]);

  return (
    <div data-testid="Markdown.Text" className={PROSE}>
      <Files value={files}>
        <ReactMarkdown remarkPlugins={PLUGINS} urlTransform={safeUrl} components={COMPONENTS}>
          {text}
        </ReactMarkdown>
      </Files>
    </div>
  );
}
