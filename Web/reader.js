const steamLogo = 'https://store.steampowered.com/favicon.ico';
const fitgirlArtwork = new URL('./assets/fitgirl-editorial.svg', import.meta.url).href;
const steamArtwork = new URL('./assets/steam-editorial.svg', import.meta.url).href;
const providers = {
  'eurogamer-es': ['eurogamer', 'Videojuegos', 'EG', 'https://www.eurogamer.es/favicon.ico'],
  'nintenderos': ['nintendo', 'Nintendo', 'N', 'https://www.nintenderos.com/favicon.ico'],
  'gaming-on-linux': ['linux', 'Linux y Steam Deck', 'GL', 'https://www.gamingonlinux.com/favicon.ico'],
  'xataka-componentes': ['tech', 'Componentes', 'X', 'https://img.weblogssl.com/css/xataka/common/favicon.ico'],
  'xataka-ia': ['tech', 'Inteligencia artificial', 'X', 'https://img.weblogssl.com/css/xataka/common/favicon.ico'],
  'factorio-blog': ['factorio', 'Desarrollo', 'F', 'https://www.factorio.com/static/img/favicon.ico'],
  'wowhead': ['wow', 'World of Warcraft', 'WH', 'https://wow.zamimg.com/images/logos/favicon-live.png'],
  'gematsu': ['gematsu', 'Videojuegos', 'G', 'https://www.gematsu.com/wp-content/themes/alpha/dist/images/favicons/favicon.ico'],
  'muylinux': ['linux', 'Linux', 'ML', 'https://www.muylinux.com/favicon.ico'],
  'fitgirl-repacks': ['tech', 'Videojuegos', 'FG', new URL('./assets/fitgirl-repacks.jpg', import.meta.url).href],
  'elpais-espana': ['eurogamer', 'España', 'EP', 'https://elpais.com/favicon.ico'],
  'europapress-nacional': ['nintendo', 'Nacional', 'EP', 'https://s01.europapress.net/imagenes/estaticos/eplogo.gif'],
  'eldiario-politica': ['gematsu', 'Política', 'ED', 'https://www.eldiario.es/favicon.ico'],
  '20minutos-nacional': ['tech', 'Nacional', '20', 'https://www.20minutos.es/favicon.ico'],
  'elmundo-espana': ['eurogamer', 'España', 'EM', 'https://e00-elmundo.uecdn.es/imagen/canalima144.gif'],
  'abc-espana': ['wow', 'España', 'ABC', 'https://www.abc.es/favicon.ico'],
  'steam-blog': ['steam', 'Steam', 'ST', steamLogo],
  'steam': ['steam', 'Anuncio de Steam', 'ST', steamLogo],
};

const symbols = {
  interested: 'M12 20s-7-4.2-7-9a4 4 0 0 1 7-2.6A4 4 0 0 1 19 11c0 4.8-7 9-7 9Z',
  'not-interested': 'M6 12h12 M4.5 12a7.5 7.5 0 1 1 15 0 7.5 7.5 0 0 1-15 0Z',
  note: 'M6 4h9l3 3v13H6z M14 4v4h4 M9 12h6m-6 4h6',
  bookmark: 'M6 4h12v16l-6-4-6 4z',
  read: 'M4 12.5 9 17l11-11',
  unread: 'M5 5.5h14v13H5z M5 7l7 6 7-6',
  arrow: 'M7 17 17 7 M8 7h9v9',
  copy: 'M8 9h11v11H8z M5 16H4V4h12v2',
  paper: 'M7 4h12v16H7z M7 8H4v10a2 2 0 0 0 2 2h1 M10 8h6 M10 12h6 M10 16h4',
};

const dateFormat = new Intl.DateTimeFormat('es', { dateStyle: 'medium' });
const timeFormat = new Intl.DateTimeFormat('es', { hour: '2-digit', minute: '2-digit' });
const mastheadDate = new Intl.DateTimeFormat('es', { weekday: 'long', month: 'long', day: 'numeric', year: 'numeric' });

function node(tag, className = '', text = '') {
  const element = document.createElement(tag);
  if (className) element.className = className;
  if (text) element.textContent = text;
  return element;
}

function glyph(name) {
  const namespace = 'http://www.w3.org/2000/svg';
  const svg = document.createElementNS(namespace, 'svg');
  svg.setAttribute('viewBox', '0 0 24 24');
  svg.setAttribute('aria-hidden', 'true');
  const path = document.createElementNS(namespace, 'path');
  path.setAttribute('d', symbols[name]);
  svg.append(path);
  return svg;
}

function action(label, icon, className, showText = false) {
  const button = node('button', className);
  button.type = 'button';
  labelButton(button, label);
  button.append(glyph(icon));
  if (showText) button.append(node('span', '', label));
  return button;
}

function labelButton(button, label) {
  button.setAttribute('aria-label', label);
  button.title = label;
}

function address(value, httpsOnly = false) {
  if (!value) return null;
  try {
    const url = new URL(value);
    return (url.protocol === 'https:' || !httpsOnly && url.protocol === 'http:') && !url.username && !url.password ? url.href : null;
  } catch { return null; }
}

function picture(url, fallback, eager, onError) {
  const image = node('img');
  image.alt = '';
  image.decoding = 'async';
  image.referrerPolicy = 'no-referrer';
  image.loading = eager ? 'eager' : 'lazy';
  if (eager) image.fetchPriority = 'high';
  image.addEventListener('load', () => image.classList.add('loaded'));
  image.addEventListener('error', () => {
    image.remove();
    onError?.();
  }, { once: true });
  image.src = url;
  fallback.append(image);
}

function wait(milliseconds, signal) {
  return new Promise(resolve => {
    if (signal.aborted) return resolve();
    const finish = () => {
      clearTimeout(timer);
      signal.removeEventListener('abort', finish);
      resolve();
    };
    const timer = setTimeout(finish, milliseconds);
    signal.addEventListener('abort', finish, { once: true });
  });
}

function artwork(item, eager, featured) {
  const steam = item.kind === 'steam' && /^steam-\d+$/.test(item.sourceId) ? item.sourceId.slice(6) : null;
  const hero = address(item.heroUrl, true);
  const cover = address(item.coverUrl, true);
  const wide = featured && matchMedia('(min-width: 66rem)').matches;
  const candidates = [...new Set([
    address(item.imageUrl, true), wide ? hero : cover, wide ? cover : hero,
    steam && `https://shared.steamstatic.com/store_item_assets/steam/apps/${steam}/header.jpg`,
  ].filter(Boolean))];
  const illustration = item.sourceId === 'fitgirl-repacks' ? fitgirlArtwork
    : steam || item.sourceId === 'steam-blog' ? steamArtwork : null;
  const art = node('div', 'artwork');
  art.setAttribute('aria-hidden', 'true');
  art.append(glyph('paper'));
  const loadNext = () => {
    const url = candidates.shift();
    if (url) {
      picture(url, art, eager, loadNext);
    } else if (illustration) {
      picture(illustration, art, eager);
    }
  };
  loadNext();
  return art;
}

function moment(value) {
  const date = value == null ? null : new Date(value * 1000);
  if (!date || !Number.isFinite(date.getTime())) return node('span', 'date', 'Sin fecha');
  const time = node('time', 'date', `${dateFormat.format(date)} · ${timeFormat.format(date)}`);
  time.dateTime = date.toISOString();
  return time;
}

export async function mountReader(host, { request, install, standalone = false }) {
  const response = await fetch(new URL('./index.html', import.meta.url), { redirect: 'error' });
  if (!response.ok) throw new Error('No se pudo cargar la edición.');
  const documentTemplate = new DOMParser().parseFromString(await response.text(), 'text/html');
  const template = documentTemplate.querySelector('#edition-template');
  if (!template) throw new Error('Falta la plantilla de Noticias.');
  const root = host.shadowRoot ?? host.attachShadow({ mode: 'open' });
  const stylesheet = node('link');
  stylesheet.rel = 'stylesheet';
  stylesheet.href = new URL('./styles.css', import.meta.url);
  const styleReady = new Promise((resolve, reject) => {
    stylesheet.addEventListener('load', resolve, { once: true });
    stylesheet.addEventListener('error', reject, { once: true });
  });
  root.replaceChildren(stylesheet);
  await styleReady;
  root.append(template.content.cloneNode(true));
  host.replaceChildren();

  const select = id => root.getElementById(id);
  const lifetime = new AbortController();
  const articles = select('articles');
  const status = select('status');
  const empty = select('empty');
  const games = select('news-games');
  const spain = select('news-spain');
  const unreadButton = select('unread');
  const order = select('news-order');
  try { order.value = localStorage.getItem('household-news-order') === 'recent' ? 'recent' : 'personal'; } catch { /* Optional preference. */ }
  const more = select('more');
  const refresh = select('refresh');
  const refreshLabel = select('refresh-label');
  const refreshInfo = select('refresh-info');
  const rss = select('rss');
  const notebook = select('notebook');
  const negative = select('negative-feedback');
  const reasons = select('negative-reasons');
  const otherReason = select('negative-other');
  const negativeStatus = select('negative-status');
  const removeRating = select('negative-remove');
  const noteText = select('note');
  const noteSave = select('save-note');
  const noteError = select('note-error');
  const undoHidden = select('undo-hidden');
  const noteForm = select('note-form');
  const installButton = select('install-news');
  const installHelp = select('install-help');
  let runningList;
  let runningRefresh;
  let cursor;
  let unread = false;
  let edition = new URLSearchParams(location.search).get('edicion') === 'espana' ? 'espana' : 'portada';
  let sources = [];
  let editing;
  let lastHidden = null;
  let undoingHidden = false;
  let loadingList = false;
  const listed = new Set();

  const now = new Date();
  select('edition').dateTime = now.toISOString();
  select('edition').textContent = mastheadDate.format(now);

  if (installButton && install) {
    installButton.hidden = false;
    installButton.addEventListener('click', async () => {
      const result = await install();
      if (result === 'accepted') installButton.hidden = true;
      installHelp.hidden = result !== 'manual' || !installHelp.hidden;
      installButton.setAttribute('aria-expanded', String(!installHelp.hidden));
    });
  }

  function showCount() {
    const count = articles.childElementCount;
    empty.hidden = count > 0;
    empty.textContent = unread ? 'Estás al día con estos titulares.' : 'No hay noticias para mostrar en esta edición.';
    more.hidden = !cursor;
  }

  function controlsReady() {
    refresh.disabled = loadingList || Boolean(runningRefresh);
    more.disabled = loadingList;
    refresh.setAttribute('aria-busy', String(Boolean(runningRefresh)));
    refreshLabel.textContent = runningRefresh ? 'Consultando RSS…' : 'Actualizar titulares';
  }

  function openNote(item, anchor, update) {
    editing = { anchor, update };
    select('note-story').textContent = item.title;
    noteText.value = item.note ?? '';
    noteError.hidden = true;
    noteSave.disabled = false;
    notebook.showModal();
    noteText.focus();
  }

  let feedbackSession;
  const reasonOptions = [...reasons.querySelectorAll('input')];
  const showOther = () => { select('negative-other-label').hidden = !reasonOptions.at(-1).checked; };

  function flushReasons(session) {
    clearTimeout(session.timer);
    if (!session.pending) return session.queue;
    const body = session.pending;
    session.pending = null;
    session.queue = session.queue.then(async () => {
      try {
        negativeStatus.textContent = 'Guardando…';
        const state = await request(`/api/articles/${encodeURIComponent(session.item.id)}/interest-reasons`, {
          method: 'PUT', body, keepalive: true,
        });
        session.item.reasons = state.reasons;
        session.item.otherReason = state.otherReason;
        session.failed = null;
        negativeStatus.textContent = '';
      } catch {
        session.failed = body;
        negativeStatus.textContent = 'No se pudieron guardar los motivos. Cierra de nuevo para reintentar.';
      }
    });
    return session.queue;
  }

  function changeReasons(delay) {
    const session = feedbackSession;
    if (!session || session.closing) return;
    const selected = reasonOptions.filter(option => option.checked).map(option => option.value);
    session.pending = { reasons: selected, other: selected.includes('other') ? otherReason.value : null };
    clearTimeout(session.timer);
    if (delay) session.timer = setTimeout(() => flushReasons(session), delay);
    else void flushReasons(session);
  }

  async function closeFeedback() {
    const session = feedbackSession;
    if (!session || session.closing) return;
    session.closing = true;
    reasons.disabled = true;
    removeRating.disabled = true;
    await session.initial;
    session.pending ??= session.failed;
    await flushReasons(session);
    if (session.failed) {
      session.closing = false;
      reasons.disabled = false;
      removeRating.disabled = false;
      return;
    }
    negative.close();
  }

  function openFeedback(item, anchor, fallback, update) {
    const session = { item, anchor, fallback, update, queue: Promise.resolve() };
    feedbackSession = session;
    reasonOptions.forEach(option => { option.checked = item.reasons?.includes(option.value) ?? false; });
    otherReason.value = item.otherReason ?? '';
    showOther();
    const alreadyRated = item.interest === 'not-interested';
    negativeStatus.textContent = alreadyRated ? '' : 'Guardando valoración…';
    reasons.disabled = removeRating.disabled = !alreadyRated;
    negative.showModal();
    session.initial = alreadyRated ? Promise.resolve() : update('interest', { interest: 'not-interested' }, '', negativeStatus)
      .then(saved => {
        if (saved) negativeStatus.textContent = '';
        const ready = item.interest === 'not-interested' && !session.closing;
        reasons.disabled = removeRating.disabled = !ready;
      });
  }

  reasons.addEventListener('change', event => {
    if (event.target === otherReason) return;
    showOther();
    changeReasons(0);
  });
  otherReason.addEventListener('input', () => changeReasons(400));
  for (const id of ['negative-x', 'negative-close']) select(id).addEventListener('click', () => void closeFeedback());
  negative.addEventListener('cancel', event => { event.preventDefault(); void closeFeedback(); });
  negative.addEventListener('click', event => {
    if (event.target !== negative) return;
    const bounds = negative.getBoundingClientRect();
    if (event.clientX < bounds.left || event.clientX > bounds.right ||
        event.clientY < bounds.top || event.clientY > bounds.bottom) void closeFeedback();
  });
  negative.addEventListener('close', () => {
    const session = feedbackSession;
    feedbackSession = null;
    if (session) (session.anchor.isConnected ? session.anchor : session.fallback).focus();
  });
  removeRating.addEventListener('click', async () => {
    const session = feedbackSession;
    if (!session || session.closing) return;
    session.closing = true;
    reasons.disabled = removeRating.disabled = true;
    await flushReasons(session);
    if (await session.update('interest', { interest: null }, 'Se quitó la marca de interés.', negativeStatus)) negative.close();
    else {
      session.closing = false;
      reasons.disabled = removeRating.disabled = false;
    }
  });

  function story(item, eager, featured) {
    const storyEdition = edition;
    const fallback = ['other', 'Noticias', item.source.slice(0, 2).toUpperCase()];
    const [theme, section, initials, icon] = providers[item.kind === 'steam' ? 'steam' : item.sourceId] ?? fallback;
    const row = node('li', 'entry');
    row.dataset.theme = theme;
    const art = artwork(item, eager, featured);
    const text = node('div', 'story-body');
    const aside = node('div', 'kicker');
    const sourceMark = node('span', 'provider-logo');
    sourceMark.setAttribute('aria-hidden', 'true');
    sourceMark.append(node('span', '', initials));
    if (icon) picture(icon, sourceMark, eager);
    aside.append(sourceMark, node('span', 'source-name', item.source), node('span', 'genre', section));

    const title = node('h3', 'story-title');
    const href = address(item.url);
    const headline = node(href ? 'a' : 'span', 'headline', item.title);
    title.append(headline);
    const meta = node('div', 'story-meta');
    const readingLabel = node('span', 'reading-label');
    meta.append(moment(item.publishedAt), readingLabel);

    const controls = node('div', 'controls');
    const votes = node('div', 'votes');
    votes.setAttribute('role', 'group');
    votes.setAttribute('aria-label', 'Interés en esta noticia');
    const interested = action('Me interesa', 'interested', 'vote', true);
    const notInterested = action('No me interesa', 'not-interested', 'vote', true);
    votes.append(interested, notInterested);

    const tools = node('div', 'utility');
    const bookmark = action('Guardar artículo', 'bookmark', 'utility-button');
    const note = action('Añadir nota', 'note', 'utility-button');
    const reading = action('Marcar leída', 'read', 'utility-button');
    tools.append(bookmark, note, reading);
    controls.append(votes, tools);
    text.append(aside, title, meta, controls);
    row.append(art, text);

    function renderState() {
      row.dataset.read = String(item.readAt != null);
      row.dataset.dismissed = String(item.interest === 'not-interested');
      readingLabel.textContent = item.readAt != null ? 'Leída' : 'Sin leer';
      interested.setAttribute('aria-pressed', String(item.interest === 'interested'));
      notInterested.setAttribute('aria-pressed', String(item.interest === 'not-interested'));
      bookmark.setAttribute('aria-pressed', String(item.savedAt != null));
      labelButton(bookmark, item.savedAt != null ? 'Quitar de guardados' : 'Guardar artículo');
      note.dataset.active = String(Boolean(item.note));
      labelButton(note, item.note ? 'Editar nota' : 'Añadir nota');
      labelButton(reading, item.readAt != null ? 'Marcar sin leer' : 'Marcar leída');
      reading.replaceChildren(glyph(item.readAt != null ? 'unread' : 'read'));
    }

    let writing = false;
    async function update(kind, body, message, errorTarget = status) {
      if (writing) return false;
      writing = true;
      controls.setAttribute('aria-busy', 'true');
      const previous = { interest: item.interest, readAt: item.readAt };
      if (kind === 'interest') {
        item.interest = body.interest;
        if (body.interest) item.readAt ??= Math.floor(Date.now() / 1000);
        renderState();
      }
      try {
        const state = await request(`/api/articles/${encodeURIComponent(item.id)}/${kind}`, {
          method: 'PUT', body, signal: lifetime.signal, keepalive: kind === 'opened',
        });
        Object.assign(item, state);
        renderState();
        const hidden = item.interest === 'not-interested';
        if (kind === 'interest' && hidden) {
          lastHidden = { id: item.id, edition: storyEdition, row, update };
          undoHidden.hidden = false;
        } else if (kind === 'interest' && lastHidden?.id === item.id) {
          lastHidden = null;
          undoHidden.hidden = true;
        }
        if (unread && item.readAt != null && row.isConnected) {
          const target = row.nextElementSibling?.querySelector('a,button') ?? unreadButton;
          if (row.contains(root.activeElement)) target.focus();
          row.remove();
          showCount();
        }
        status.textContent = message;
        return true;
      } catch {
        if (kind === 'interest' && !lifetime.signal.aborted) {
          Object.assign(item, previous);
          renderState();
          try {
            const state = await request(`/api/articles/${encodeURIComponent(item.id)}/state`, { signal: lifetime.signal });
            Object.assign(item, state);
            renderState();
            if (unread && item.readAt != null && row.isConnected) {
              if (row.contains(root.activeElement)) unreadButton.focus();
              row.remove();
              showCount();
            }
          } catch { /* The last confirmed view remains available. */ }
        }
        if (!lifetime.signal.aborted) errorTarget.textContent = 'No se pudo guardar el cambio. Inténtalo de nuevo.';
        return false;
      } finally {
        writing = false;
        controls.removeAttribute('aria-busy');
      }
    }

    if (href) {
      headline.href = href;
      headline.target = '_blank';
      headline.rel = 'noopener noreferrer';
      headline.append(glyph('arrow'));
      const recordOpen = () => void update('opened', undefined, 'Noticia leída.');
      headline.addEventListener('click', recordOpen);
      headline.addEventListener('auxclick', event => { if (event.button === 1) recordOpen(); });
      if (standalone && navigator.clipboard?.writeText) {
        const copy = action('Copiar enlace para otro navegador', 'copy', 'utility-button');
        copy.addEventListener('click', async () => {
          try {
            await navigator.clipboard.writeText(href);
            copy.replaceChildren(glyph('read'));
            labelButton(copy, 'Enlace copiado');
            status.textContent = 'Enlace copiado. Pégalo en el navegador que prefieras.';
            await wait(1800, lifetime.signal);
            copy.replaceChildren(glyph('copy'));
            labelButton(copy, 'Copiar enlace para otro navegador');
          } catch {
            status.textContent = 'No se pudo copiar. Mantén pulsado el titular para copiar el enlace.';
          }
        });
        tools.append(copy);
      }
    }
    interested.addEventListener('click', () => {
      const interest = item.interest === 'interested' ? null : 'interested';
      void update('interest', { interest }, interest ? 'Guardada: me interesa.' : 'Se quitó la marca de interés.');
    });
    notInterested.addEventListener('click', () => {
      if (!writing) openFeedback(item, notInterested, unreadButton, update);
    });
    bookmark.addEventListener('click', () => {
      const saved = item.savedAt == null;
      void update('saved', { saved }, saved ? 'Artículo guardado.' : 'Artículo retirado de guardados.');
    });
    reading.addEventListener('click', () => {
      const read = item.readAt == null;
      void update('reading', { read }, read ? 'Noticia leída.' : 'Noticia marcada como sin leer.');
    });
    note.addEventListener('click', () => {
      if (!writing) openNote(item, note, update);
    });
    renderState();
    return row;
  }

  async function load(append = false, manual = false) {
    runningList?.abort();
    const task = new AbortController();
    runningList = task;
    const signal = AbortSignal.any([lifetime.signal, task.signal]);
    const query = new URLSearchParams({ edition, unread: String(unread), includeDismissed: 'true' });
    if (edition === 'portada') query.set('order', order.value);
    if (append && cursor) query.set('before', cursor);
    loadingList = true;
    controlsReady();
    if (!manual) status.textContent = append ? 'Cargando más titulares…' : 'Cargando titulares…';
    try {
      const page = await request(`/api/articles?${query}`, { signal });
      if (signal.aborted) return false;
      if (!append) {
        articles.replaceChildren();
        listed.clear();
      }
      const incoming = page.items.filter(item => !listed.has(item.id));
      incoming.forEach(item => listed.add(item.id));
      articles.append(...incoming.map((item, index) => story(item, !append && index < 4, !append && incoming.length >= 4 && index === 0)));
      cursor = page.next;
      showCount();
      if (!manual) status.textContent = '';
      return true;
    } catch {
      if (!signal.aborted) status.textContent = 'No se pudo cargar la edición. Pulsa Actualizar titulares para reintentar.';
      return false;
    } finally {
      if (runningList === task) {
        loadingList = false;
        controlsReady();
      }
    }
  }

  function showEdition() {
    order.hidden = edition !== 'portada';
    games.setAttribute('aria-pressed', String(edition === 'portada'));
    spain.setAttribute('aria-pressed', String(edition === 'espana'));
    select('timeline-title').textContent = edition === 'espana' ? 'Política y actualidad española' : 'Últimas noticias';
    const section = sources.filter(source => source.edition === edition);
    const rssCount = section.filter(source => source.kind === 'rss').length;
    const steamCount = section.length - rssCount;
    select('catalog-count').textContent = !sources.length ? '' : steamCount ? `${rssCount} RSS · ${steamCount} juegos` : `${rssCount} RSS`;
    const lastCheck = Math.max(0, ...section.filter(source => source.kind === 'rss').map(source => source.checkedAt ?? 0));
    const outside = section.filter(source => source.kind === 'rss' && source.error).length;
    const lastTime = lastCheck ? `Última consulta RSS: ${timeFormat.format(new Date(lastCheck * 1000))}` : 'Consulta los RSS de esta edición';
    refreshInfo.textContent = lastTime + (outside ? ` · ${outside} ${outside === 1 ? 'fuente sin actualizar' : 'fuentes sin actualizar'}` : '');
    if (sources.length) {
      select('sources-status').textContent = `${section.length} fuentes en esta edición. El Beelink las consulta en segundo plano.`;
      select('sources-list').replaceChildren(...section.map(source => node('li', '', `${source.name} · ${source.error
        ?? (source.lastSuccessAt ? `última consulta ${timeFormat.format(new Date(source.lastSuccessAt * 1000))}` : 'primera consulta pendiente')}`)));
    }
  }

  async function loadSources(signal = lifetime.signal) {
    try {
      const next = await request('/api/sources', { signal });
      if (signal.aborted) return [];
      sources = next;
      showEdition();
      return next;
    } catch {
      if (!signal.aborted) select('sources-status').textContent = 'No se pudo consultar el estado de las fuentes.';
      return [];
    }
  }

  async function refreshEdition() {
    if (runningRefresh) return;
    const task = new AbortController();
    runningRefresh = task;
    const signal = AbortSignal.any([lifetime.signal, task.signal]);
    const selected = edition;
    controlsReady();
    status.textContent = 'Consultando los RSS de esta edición…';
    try {
      const previous = new Map((await loadSources(signal)).map(source => [source.id, source.checkedAt]));
      const result = await request(`/api/refresh?edition=${selected}`, { method: 'PUT', signal });
      let pending = result.sources ?? [];
      const until = Date.now() + 20000;
      while (pending.length && Date.now() < until && !signal.aborted) {
        await wait(1800, signal);
        if (signal.aborted) return;
        const current = new Map((await loadSources(signal)).map(source => [source.id, source.checkedAt]));
        pending = pending.filter(id => !current.has(id) || current.get(id) === previous.get(id));
      }
      if (signal.aborted || !await load(false, true) || signal.aborted) return;
      status.textContent = pending.length ? 'Consulta en curso; ya ves los titulares disponibles.'
        : result.queued ? 'Consulta terminada. Se recargó la lista.' : 'Lista recargada. Ninguna fuente estaba lista para otra consulta.';
    } catch {
      if (!signal.aborted) {
        await load(false, true);
        if (!signal.aborted) status.textContent = 'No se pudo solicitar la consulta RSS. Se muestran los últimos titulares disponibles.';
      }
    } finally {
      if (runningRefresh === task) {
        runningRefresh = null;
        controlsReady();
      }
    }
  }

  function reloadEdition() {
    articles.replaceChildren();
    empty.hidden = true;
    cursor = null;
    more.hidden = true;
    void load();
  }

  function selectEdition(next) {
    if (edition === next) return;
    runningRefresh?.abort();
    runningRefresh = null;
    edition = next;
    const url = new URL(location.href);
    if (edition === 'espana') url.searchParams.set('edicion', edition);
    else url.searchParams.delete('edicion');
    history.replaceState(history.state, '', url);
    showEdition();
    reloadEdition();
  }

  undoHidden.addEventListener('click', async () => {
    if (!lastHidden || undoingHidden) return;
    const previous = lastHidden;
    undoingHidden = true;
    undoHidden.setAttribute('aria-disabled', 'true');
    try {
      if (previous.row.isConnected) {
        const saved = await previous.update('interest', { interest: null }, 'Noticia recuperada.');
        if (saved && document.activeElement) (previous.row.querySelector('a') ?? unreadButton).focus();
        return;
      }
      await request(`/api/articles/${encodeURIComponent(previous.id)}/interest`, {
        method: 'PUT', body: { interest: null }, signal: lifetime.signal,
      });
      if (lastHidden === previous) {
        const returnFocus = root.activeElement === undoHidden;
        lastHidden = null;
        undoHidden.hidden = true;
        if (returnFocus) unreadButton.focus();
      }
      if (edition === previous.edition && !unread) await load();
      status.textContent = 'Noticia recuperada.';
    } catch {
      if (!lifetime.signal.aborted) status.textContent = 'No se pudo recuperar la noticia. Inténtalo de nuevo.';
    } finally {
      undoingHidden = false;
      undoHidden.removeAttribute('aria-disabled');
    }
  });
  noteText.addEventListener('keydown', event => {
    if (event.key !== 'Enter' || event.shiftKey || event.altKey || event.metaKey || event.isComposing) return;
    event.preventDefault();
    if (!event.repeat && !noteSave.disabled) noteForm.requestSubmit(noteSave);
  });
  noteForm.addEventListener('submit', async event => {
    event.preventDefault();
    if (!editing || noteSave.disabled) return;
    const current = editing;
    noteSave.disabled = true;
    noteError.hidden = true;
    const saved = await current.update('note', { note: noteText.value }, 'Nota actualizada.', noteError);
    if (editing !== current || !notebook.open) return;
    if (saved) notebook.close();
    else {
      noteError.hidden = false;
      noteSave.disabled = false;
    }
  });
  select('cancel-note').addEventListener('click', () => notebook.close());
  notebook.addEventListener('close', () => {
    const anchor = editing?.anchor;
    editing = null;
    if (anchor?.isConnected) anchor.focus();
  });
  select('rss').addEventListener('click', async () => {
    rss.disabled = true;
    const selected = edition;
    try {
      const feed = await request(`/rss.xml?edition=${selected}`, { signal: lifetime.signal });
      const url = URL.createObjectURL(feed);
      const download = node('a');
      download.href = url;
      download.download = selected === 'espana' ? 'household-actualidad-espanola.xml' : 'household-noticias.xml';
      download.click();
      setTimeout(() => URL.revokeObjectURL(url), 1000);
    } catch {
      if (!lifetime.signal.aborted) status.textContent = 'No se pudo descargar el RSS.';
    } finally { rss.disabled = false; }
  });
  root.querySelector('.skip-link').addEventListener('click', event => {
    event.preventDefault();
    select('titulares').focus();
  });
  games.addEventListener('click', () => selectEdition('portada'));
  spain.addEventListener('click', () => selectEdition('espana'));
  unreadButton.addEventListener('click', () => {
    unread = !unread;
    unreadButton.setAttribute('aria-pressed', String(unread));
    reloadEdition();
  });
  order.addEventListener('change', () => {
    try { localStorage.setItem('household-news-order', order.value); } catch { /* Still usable for this visit. */ }
    reloadEdition();
  });
  refresh.addEventListener('click', () => { void refreshEdition(); });
  more.addEventListener('click', () => { void load(true); });
  showEdition();
  void load();
  void loadSources();

  return () => {
    if (feedbackSession) void flushReasons(feedbackSession);
    lifetime.abort();
    if (notebook.open) notebook.close();
    root.replaceChildren();
  };
}
