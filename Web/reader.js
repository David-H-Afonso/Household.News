const articles = document.querySelector('#articles');
const status = document.querySelector('#status');
const more = document.querySelector('#more');
const refresh = document.querySelector('#refresh');
const unreadButton = document.querySelector('#unread');
const allButton = document.querySelector('#all');
const sourcesStatus = document.querySelector('#sources-status');
const sourcesList = document.querySelector('#sources-list');
const edition = document.querySelector('#edition');
const formatDate = new Intl.DateTimeFormat('es', { dateStyle: 'medium', timeStyle: 'short' });

let unread = false;
let next = null;
let reading = null;

const today = new Date();
edition.dateTime = today.toISOString();
edition.textContent = new Intl.DateTimeFormat('es', { weekday: 'long', month: 'long', day: 'numeric' }).format(today);

function node(tag, className, text) {
  const element = document.createElement(tag);
  if (className) element.className = className;
  if (text) element.textContent = text;
  return element;
}

function safeLink(value) {
  try {
    const url = new URL(value);
    if (['https:', 'http:'].includes(url.protocol)) return url.href;
  } catch { /* malformed or missing link */ }
  return null;
}

async function setRead(item, row, button, read) {
  if (button.disabled || read === (item.readAt !== null)) return;
  button.disabled = true;
  try {
    const reply = await fetch(`/api/articles/${encodeURIComponent(item.id)}/reading`, {
      method: 'PUT', keepalive: true,
      headers: { 'Content-Type': 'application/json', 'X-Noticias-Client': '1' },
      body: JSON.stringify({ read }),
    });
    if (!reply.ok) throw new Error('reading');
    item.readAt = read ? Date.now() / 1000 : null;
    row.dataset.read = String(read);
    button.textContent = read ? 'Marcar sin leer' : 'Marcar leída';
    if (unread && read) {
      if (row.contains(document.activeElement)) {
        (row.nextElementSibling?.querySelector('a,button') ?? unreadButton).focus();
      }
      row.remove();
    }
    status.textContent = read ? 'Marcada como leída.' : 'Marcada como pendiente de lectura.';
  } catch {
    status.textContent = 'No se pudo guardar el estado de lectura. Puedes reintentarlo.';
  } finally {
    button.disabled = false;
  }
}

function entry(item) {
  const row = node('li', 'entry');
  row.dataset.read = String(item.readAt !== null);
  row.dataset.source = item.sourceId;
  const content = node('div');
  const channel = node('div', 'category');
  const markText = item.kind === 'steam' ? 'ST' : item.source.slice(0, 1).toUpperCase();
  const providerMark = node('span', 'provider-mark', markText);
  providerMark.setAttribute('aria-hidden', 'true');
  channel.append(providerMark);
  channel.append(node('span', null, item.source));
  const title = node('h2');
  const address = safeLink(item.url);
  const text = node(address ? 'a' : 'span', 'story', item.title);
  const mark = node('button', 'reading', item.readAt !== null ? 'Marcar sin leer' : 'Marcar leída');
  mark.type = 'button';
  mark.addEventListener('click', () => setRead(item, row, mark, item.readAt === null));
  if (address) {
    text.href = address;
    text.target = '_blank';
    text.rel = 'noopener noreferrer';
    text.addEventListener('click', () => setRead(item, row, mark, true));
  }
  title.append(text);
  const moment = item.publishedAt ? new Date(item.publishedAt * 1000) : null;
  const meta = node('p', 'meta', moment && !Number.isNaN(moment.getTime()) ? formatDate.format(moment) : 'Sin fecha de publicación');
  content.append(channel, title, meta);
  row.append(content, mark);
  return row;
}

async function load(append = false) {
  reading?.abort();
  reading = new AbortController();
  const current = reading;
  const query = new URLSearchParams({ unread: String(unread) });
  if (append && next) query.set('before', next);
  refresh.disabled = true;
  more.disabled = true;
  status.textContent = append ? 'Cargando más titulares…' : 'Consultando el recolector…';
  try {
    const response = await fetch(`/api/articles?${query}`, { signal: current.signal });
    if (!response.ok) throw new Error('articles');
    const page = await response.json();
    if (current.signal.aborted) return;
    if (!append) articles.replaceChildren();
    articles.append(...page.items.map(entry));
    next = page.next;
    more.hidden = !next;
    status.textContent = articles.childElementCount
      ? `${articles.childElementCount} titulares en pantalla.`
      : unread ? 'No tienes noticias pendientes de lectura en esta lista.' : 'Todavía no hay titulares. Consulta el estado de las fuentes.';
  } catch (error) {
    if (error.name !== 'AbortError') status.textContent = 'El recolector no está disponible. Prueba a actualizar la lista.';
  } finally {
    if (reading === current) {
      refresh.disabled = false;
      more.disabled = false;
    }
  }
}

async function loadSources() {
  try {
    const response = await fetch('/api/sources');
    if (!response.ok) throw new Error('sources');
    const sources = await response.json();
    sourcesStatus.textContent = `${sources.length} fuentes configuradas. El Beelink las consulta en segundo plano.`;
    sourcesList.replaceChildren(...sources.map(source => node('li', null, `${source.name} · ${source.error
      ?? (source.lastSuccessAt ? `última consulta correcta ${formatDate.format(new Date(source.lastSuccessAt * 1000))}` : 'primera consulta pendiente')}`)));
  } catch { sourcesStatus.textContent = 'No se pudo consultar el estado de las fuentes.'; }
}

function filter(onlyUnread) {
  if (unread === onlyUnread) return;
  unread = onlyUnread;
  unreadButton.setAttribute('aria-pressed', String(unread));
  allButton.setAttribute('aria-pressed', String(!unread));
  articles.replaceChildren();
  more.hidden = true;
  next = null;
  void load();
}

allButton.addEventListener('click', () => filter(false));
unreadButton.addEventListener('click', () => filter(true));
refresh.addEventListener('click', () => { void load(); void loadSources(); });
more.addEventListener('click', () => load(true));
void load();
void loadSources();
