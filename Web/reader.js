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
  'vidaextra': ['eurogamer', 'Videojuegos', 'VE', 'https://img.weblogssl.com/css/vidaextra/common/favicon.ico'],
  '3djuegos': ['eurogamer', 'Videojuegos', '3D', 'https://img.weblogssl.com/css/3djuegos/common/favicon.ico'],
  'anaitgames': ['eurogamer', 'Videojuegos', 'AN', 'https://www.anaitgames.com/wp-content/themes/anait/assets/img/favicon.svg'],
  'gamesindustry': ['tech', 'Industria', 'GI', 'https://www.gamesindustry.biz/favicon.ico'],
  'game-developer': ['tech', 'Desarrollo', 'GD', 'https://www.gamedeveloper.com/favicon.ico'],
  'vgc': ['eurogamer', 'Videojuegos', 'VG', 'https://www.videogameschronicle.com/wp-content/themes/alpha/dist/images/favicons/favicon.ico'],
  'digital-foundry': ['tech', 'Rendimiento', 'DF', 'https://www.digitalfoundry.net/favicon.ico'],
  'dsogaming': ['tech', 'PC', 'DS', 'https://www.dsogaming.com/favicon.ico'],
  'pcgamer': ['tech', 'PC', 'PC', 'https://cdn.mos.cms.futurecdn.net/flexiimages/bek1mr9gj01762166952.png'],
  'rpg-site': ['gematsu', 'RPG', 'RPG', 'https://www.rpgsite.net/favicon.ico'],
  'eurogamer-uk': ['eurogamer', 'Videojuegos', 'EG', 'https://www.eurogamer.net/favicon.ico'],
  'rock-paper-shotgun': ['tech', 'PC', 'RPS', 'https://www.rockpapershotgun.com/favicon.ico'],
  'nintendo-life': ['nintendo', 'Nintendo', 'NL', 'https://www.nintendolife.com/favicon.ico'],
  'nintendo-everything': ['nintendo', 'Nintendo', 'NE', 'https://nintendoeverything.com/wp-content/uploads/cropped-OLmaPV3Y_400x400-1.jpg'],
  'instant-gaming-news-es': ['eurogamer', 'Videojuegos', 'IG', 'https://news.instant-gaming.com/assets/images/icons/favicon-ign.ico'],
  'vandal': ['eurogamer', 'Videojuegos', 'V', 'https://vandal.elespanol.com/favicon.ico'],
  'hardzone': ['tech', 'Tecnología', 'HZ', 'https://hardzone.es/imgs/sites/hardzone.es/favicon/favicon-96x96.png'],
  'steam': ['steam', 'Anuncio de Steam', 'ST', steamLogo],
};

const symbols = {
  preview: 'M2 12s4-6 10-6 10 6 10 6-4 6-10 6-10-6-10-6Z M12 9a3 3 0 1 0 0 6 3 3 0 0 0 0-6Z',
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
const deferredArtwork = new WeakMap();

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

function picture(url, fallback, eager, onError, release) {
  const image = node('img');
  image.alt = '';
  image.decoding = 'async';
  image.referrerPolicy = 'no-referrer';
  image.loading = eager ? 'eager' : 'lazy';
  if (eager) image.fetchPriority = 'high';
  image.addEventListener('load', () => {
    image.classList.add('loaded');
    release?.();
  }, { once: true });
  image.addEventListener('error', () => {
    image.remove();
    release?.();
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

function artwork(item, eager, featured, loadArtwork) {
  const steam = item.kind === 'steam' && /^steam-\d+$/.test(item.sourceId) ? item.sourceId.slice(6) : null;
  const hero = address(item.heroUrl, true);
  const cover = address(item.coverUrl, true);
  const wide = featured && matchMedia('(min-width: 66rem)').matches;
  const candidates = [...new Set([
    wide ? hero : cover, wide ? cover : hero,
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
      picture(illustration, art, eager, () => { art.dataset.noImage = 'true'; });
    } else {
      art.dataset.noImage = 'true';
      art.querySelector(':scope > svg')?.remove();
      const mark = providers[item.sourceId]?.[2] || 'RSS';
      const fallback = node('span', 'artwork-source-mark', mark);
      fallback.setAttribute('aria-hidden', 'true');
      art.append(fallback);
    }
  };
  if (item.imageUrl && loadArtwork) {
    const loadRemoteArtwork = async () => {
      try {
        const blob = await loadArtwork(item.id);
        if (!(blob instanceof Blob)) throw Error();
        const url = URL.createObjectURL(blob);
        picture(url, art, eager, () => { URL.revokeObjectURL(url); loadNext(); }, () => URL.revokeObjectURL(url));
      } catch {
        loadNext();
      }
    };
    if (eager || !('IntersectionObserver' in window)) void loadRemoteArtwork();
    else {
      art.dataset.lazyCover = item.id;
      deferredArtwork.set(art, loadRemoteArtwork);
    }
  } else loadNext();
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
  const loadArtwork = id => request(`/api/articles/${encodeURIComponent(id)}/artwork`, { signal: lifetime.signal });
  const coverObserver = 'IntersectionObserver' in window ? new IntersectionObserver(entries => {
    for (const { target, isIntersecting } of entries) {
      if (!isIntersecting) continue;
      coverObserver.unobserve(target);
      const load = deferredArtwork.get(target);
      deferredArtwork.delete(target);
      if (load) void load();
    }
  }, { rootMargin: '350px' }) : null;
  const articles = select('articles');
  const status = select('status');
  const empty = select('empty');
  const games = select('news-games');
  const spain = select('news-spain');
  const unreadButton = select('unread');
  const order = select('news-order');
  const sectionFilter = select('news-section');
  const profileStatus = select('profile-status');
  const subscriptionList = select('subscription-list');
  const subscriptionQuery = select('subscription-query');
  const subscriptionSave = select('save-subscriptions');
  const subscriptionStatus = select('subscription-status');
  const subscriptionPreview = select('subscription-preview');
  const settings = select('news-settings');
  const settingsTrigger = select('open-settings');
  const settingsTabs = [...settings.querySelectorAll('[role=tab]')];
  const gameList = select('game-list');
  const gameQuery = select('game-query');
  const gameEnabled = select('game-profile-enabled');
  const gameSave = select('save-games');
  let previewRequest;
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
  const profiles = {};
  let editing;
  let lastHidden = null;
  let undoingHidden = false;
  let loadingList = false;
  const listed = new Set();

  function filterDirectory() {
    const text = subscriptionQuery.value.trim().toLowerCase();
    let matches = 0;
    for (const row of subscriptionList.querySelectorAll('.subscription-row')) {
      row.hidden = !row.dataset.search.includes(text);
      if (!row.hidden) matches++;
    }
    for (const group of subscriptionList.children) group.hidden = !group.querySelector('.subscription-row:not([hidden])');
    select('subscription-empty').hidden = matches > 0;
  }

  function showDirectory(profile) {
    const available = new Set(profile.catalog.map(source => source.id));
    const subscribed = new Set((profile.subscribedSourceIds ?? []).filter(id => available.has(id)));
    select('subscription-count').textContent = `(${subscribed.size})`;
    const groups = new Map([['portada', node('details', 'subscription-group')], ['espana', node('details', 'subscription-group')]]);
    for (const [edition, group] of groups) {
      group.open = subscriptionList.querySelector(`[data-edition="${edition}"]`)?.open ?? edition === 'portada';
      group.dataset.edition = edition;
      const tools = node('div', 'bulk-actions');
      for (const checked of [true, false]) {
        const button = node('button', '', checked ? 'Marcar todos' : 'Desmarcar todos');
        button.type = 'button';
        button.addEventListener('click', () => {
          if (subscriptionList.inert) return;
          for (const input of group.querySelectorAll('input[type=checkbox]')) input.checked = checked;
          subscriptionSave.disabled = false;
        });
        tools.append(button);
      }
      group.append(node('summary', '', edition === 'espana' ? 'Actualidad' : 'Videojuegos'), tools,
        node('div', 'subscription-rows'));
    }
    for (const source of profile.catalog) {
      const row = node('div', 'subscription-row');
      row.dataset.search = `${source.name} ${source.id} ${source.url}`.toLowerCase();
      const label = node('label');
      const checkbox = node('input');
      checkbox.type = 'checkbox';
      checkbox.value = source.id;
      checkbox.checked = subscribed.has(source.id);
      label.append(checkbox, node('span', '', source.name));
      const preview = action(`Vista previa de ${source.name}`, 'preview', 'edition-settings');
      preview.addEventListener('click', () => void showPreview(source));
      row.append(label, preview);
      groups.get(source.edition)?.lastElementChild.append(row);
    }
    subscriptionList.replaceChildren(...groups.values());
    subscriptionSave.disabled = true;
    filterDirectory();
  }

  async function showPreview(source) {
    const requestId = {};
    previewRequest = requestId;
    subscriptionPreview.hidden = false;
    subscriptionPreview.replaceChildren(node('span', '', 'Cargando muestra…'));
    try {
      const { article } = await request(`/api/directory/${encodeURIComponent(source.id)}/preview`, { signal: lifetime.signal });
      if (previewRequest !== requestId) return;
      if (!article) {
        subscriptionPreview.replaceChildren(node('span', '', 'Aún no hay un titular recolectado de este medio.'));
        return;
      }
      const art = artwork(article, true, false, loadArtwork);
      const summary = node('div');
      summary.append(node('strong', '', article.title), node('p', '', article.imageUrl
        ? '' : 'Sin portada.'));
      art.querySelector('img')?.addEventListener('error', () => {
        summary.lastElementChild.textContent = 'La portada no está disponible en este momento.';
      }, { once: true });
      subscriptionPreview.replaceChildren(art, summary);
    } catch {
      if (previewRequest === requestId) subscriptionPreview.replaceChildren(node('span', '', 'No se pudo consultar la muestra.'));
    }
  }
  subscriptionQuery.addEventListener('input', filterDirectory);
  const addFeed = select('add-feed');
  addFeed.addEventListener('submit', async event => {
    event.preventDefault();
    if (!subscriptionSave.disabled) {
      subscriptionStatus.textContent = 'Guarda primero las suscripciones pendientes.';
      return;
    }
    const button = addFeed.querySelector('button');
    const body = Object.fromEntries(new FormData(addFeed));
    body.name = body.name.trim();
    body.url = body.url.trim();
    button.disabled = true;
    try {
      await request('/api/personal-feeds', { method: 'PUT', body, signal: lifetime.signal });
      addFeed.reset();
      subscriptionQuery.value = '';
      subscriptionStatus.textContent = 'Fuente añadida. Primera consulta pendiente.';
      await Promise.allSettled([loadProfile('sources', true), loadSources()]);
      reloadEdition();
    } catch { subscriptionStatus.textContent = 'No se pudo añadir. Usa un RSS público con URL HTTPS.'; }
    finally { button.disabled = false; }
  });
  settingsTrigger.addEventListener('click', () => settings.showModal());
  select('close-settings').addEventListener('click', () => settings.close());
  settings.addEventListener('close', () => settingsTrigger.focus());
  settings.addEventListener('click', event => {
    if (event.target !== settings) return;
    const rect = settings.getBoundingClientRect();
    if (event.clientX < rect.left || event.clientX > rect.right || event.clientY < rect.top || event.clientY > rect.bottom)
      settings.close();
  });
  function chooseSettingsTab(tab) {
    for (const button of settingsTabs) {
      button.setAttribute('aria-selected', String(button === tab));
      button.tabIndex = button === tab ? 0 : -1;
      select(button.getAttribute('aria-controls')).hidden = button !== tab;
    }
  }
  settingsTabs.forEach((tab, index) => {
    tab.addEventListener('click', () => chooseSettingsTab(tab));
    tab.addEventListener('keydown', event => {
      const direction = event.key === 'ArrowLeft' ? -1 : event.key === 'ArrowRight' ? 1 : 0;
      const next = event.key === 'Home' ? settingsTabs[0] : event.key === 'End' ? settingsTabs.at(-1)
        : direction ? settingsTabs[(index + direction + settingsTabs.length) % settingsTabs.length] : null;
      if (!next) return;
      event.preventDefault();
      chooseSettingsTab(next);
      next.focus();
    });
  });

  function filterGames() {
    const text = gameQuery.value.trim().toLowerCase();
    for (const label of gameList.children) label.hidden = !label.dataset.search.includes(text);
  }
  for (const action of ['all', 'none']) select(`${action}-games`).addEventListener('click', () => {
      const inputs = [...gameList.querySelectorAll('input[type=checkbox]')];
      if (inputs.length === 0 || gameList.inert) return;
      for (const input of inputs) input.checked = action === 'all';
      gameSave.disabled = false;
  });
  function showGames(profile) {
    const followed = new Set(profile.followedAppIds);
    gameEnabled.checked = profile.enabled;
    gameList.replaceChildren(...profile.catalog.map(game => {
      const label = node('label');
      label.dataset.search = `${game.name} ${game.appId}`.toLowerCase();
      const input = node('input');
      input.type = 'checkbox';
      input.value = String(game.appId);
      input.checked = followed.has(game.appId);
      label.append(input, node('span', '', game.name));
      return label;
    }));
    gameSave.disabled = true;
    filterGames();
  }
  for (const input of [gameEnabled, gameList]) input.addEventListener('change', () => { gameSave.disabled = false; });
  gameQuery.addEventListener('input', filterGames);
  gameSave.addEventListener('click', async () => {
    const { topics, sections } = profiles.games;
    const body = { kind: 'games', version: 1, enabled: gameEnabled.checked, topics, sections,
      followedAppIds: [...gameList.querySelectorAll(':checked')].map(input => Number(input.value)) };
    gameSave.disabled = true;
    gameList.inert = true;
    gameEnabled.disabled = true;
    try {
      await request('/api/profiles/games', { method: 'PUT', body, signal: lifetime.signal });
      profiles.games = { ...profiles.games, ...body };
      profileStatus.textContent = 'Preferencias guardadas.';
      reloadEdition();
    } catch {
      profileStatus.textContent = 'No se pudieron guardar los juegos.';
      gameSave.disabled = false;
    } finally {
      gameList.inert = false;
      gameEnabled.disabled = false;
    }
  });
  subscriptionList.addEventListener('change', () => { subscriptionSave.disabled = false; });
  subscriptionSave.addEventListener('click', async () => {
    const sourceIds = [...subscriptionList.querySelectorAll('input:checked')].map(input => input.value);
    subscriptionSave.disabled = true;
    subscriptionList.inert = true;
    subscriptionStatus.textContent = 'Guardando tus RSS…';
    try {
      await request('/api/subscriptions', { method: 'PUT', body: { sourceIds }, signal: lifetime.signal });
      profiles.sources.subscribedSourceIds = sourceIds;
      select('subscription-count').textContent = `(${sourceIds.length})`;
      subscriptionStatus.textContent = 'Tus RSS se han guardado.';
      await loadSources();
      reloadEdition();
    } catch {
      subscriptionStatus.textContent = 'No se pudieron guardar tus RSS.';
      subscriptionSave.disabled = false;
    } finally { subscriptionList.inert = false; }
  });

  function showSections() {
    const active = sources.filter(source => source.edition === edition);
    const ids = new Set(active.map(source => source.id));
    const labels = new Set();
    for (const [kind, profile] of Object.entries(profiles)) {
      for (const [label, members] of Object.entries(profile.sections)) {
        if (members.some(id => ids.has(kind === 'games' ? `steam-${id}` : id))) labels.add(label);
      }
    }
    const previous = sectionFilter.value;
    sectionFilter.replaceChildren(new Option('Todas las secciones', ''),
      ...[...labels].sort((a, b) => a.localeCompare(b, 'es')).map(label => new Option(label, label)));
    sectionFilter.value = labels.has(previous) ? previous : '';
    sectionFilter.hidden = labels.size === 0;
  }

  async function loadProfile(kind, updateDirectory = false) {
    const profile = await request(`/api/profiles/${kind}`, { signal: lifetime.signal });
    profiles[kind] = profile;
    if (kind === 'sources' && updateDirectory) showDirectory(profile);
    if (kind === 'games' && updateDirectory) showGames(profile);
    showSections();
    return profile;
  }

  for (const kind of ['games', 'sources']) {
    const status = kind === 'games' ? profileStatus : subscriptionStatus;
    const input = select(`profile-${kind}-file`);
    const exportButton = select(`export-${kind}`);
    const importButton = select(`import-${kind}`);
    exportButton.addEventListener('click', async () => {
      exportButton.disabled = true;
      try {
        const profile = await loadProfile(kind);
        const url = URL.createObjectURL(new Blob([JSON.stringify(profile, null, 2) + '\n'], { type: 'application/json' }));
        const download = node('a');
        download.href = url;
        download.download = kind === 'games' ? 'household-noticias-juegos.json' : 'household-noticias-fuentes.json';
        download.click();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
        status.textContent = 'JSON descargado.';
      } catch {
        status.textContent = 'No se pudo exportar el perfil.';
      } finally { exportButton.disabled = false; }
    });
    importButton.addEventListener('click', () => input.click());
    input.addEventListener('change', async () => {
      const file = input.files[0];
      input.value = '';
      if (!file) return;
      importButton.disabled = true;
      status.textContent = 'Importando…';
      try {
        if (file.size > 256 * 1024) throw Error();
        const parsed = JSON.parse(await file.text());
        if (parsed?.kind !== kind || parsed.version !== 1) throw Error();
        const fields = kind === 'games' ? ['enabled', 'followedAppIds', 'topics', 'sections']
          : ['weights', 'sections', 'subscribedSourceIds', 'customFeeds'];
        const body = { kind, version: 1 };
        for (const field of fields) body[field] = parsed[field];
        if (new TextEncoder().encode(JSON.stringify(body)).length > 8192) {
          status.textContent = 'El perfil supera 8 KiB. Reduce el número de secciones o miembros.';
          return;
        }
        await request(`/api/profiles/${kind}`, { method: 'PUT', body, signal: lifetime.signal });
        status.textContent = 'Perfil guardado.';
        await Promise.allSettled([loadProfile(kind, true), loadSources()]);
        reloadEdition();
      } catch {
        status.textContent = 'No se pudo importar. Revisa el formato, los identificadores y los pesos.';
      } finally { importButton.disabled = false; }
    });
    void loadProfile(kind, true).catch(() => {
      if (kind === 'sources') subscriptionStatus.textContent = 'No se pudo cargar el directorio. Recarga el lector.';
    });
  }

  const backupInput = select('backup-file');
  const backupStatus = select('backup-status');
  const exportBackup = select('export-backup');
  const importBackup = select('import-backup');
  exportBackup.addEventListener('click', async () => {
    exportBackup.disabled = true;
    try {
      const backup = await request('/api/backup', { signal: lifetime.signal });
      const url = URL.createObjectURL(new Blob([JSON.stringify(backup) + '\n'], { type: 'application/json' }));
      const download = node('a');
      download.href = url;
      download.download = `household-noticias-copia-${new Date().toISOString().slice(0, 10)}.json`;
      download.click();
      setTimeout(() => URL.revokeObjectURL(url), 1000);
      backupStatus.textContent = 'Copia preparada. Guárdala en un lugar privado.';
    } catch { backupStatus.textContent = 'No se pudo descargar tu copia.'; }
    finally { exportBackup.disabled = false; }
  });
  importBackup.addEventListener('click', () => backupInput.click());
  backupInput.addEventListener('change', async () => {
    const file = backupInput.files[0];
    backupInput.value = '';
    if (!file) return;
    if (file.size > 8 * 1024 * 1024) {
      backupStatus.textContent = 'La copia supera el límite de restauración de 8 MiB.';
      return;
    }
    if (!window.confirm('La copia sustituirá tus perfiles y los estados de los artículos que incluye. ¿Restaurar en esta cuenta?')) return;
    importBackup.disabled = true;
    backupStatus.textContent = 'Validando y subiendo la copia…';
    try {
      const bytes = new TextEncoder().encode(JSON.stringify(JSON.parse(await file.text())));
      const upload = crypto.randomUUID();
      let result;
      for (let offset = 0, index = 0; offset < bytes.length; offset += 4096, index++) {
        const data = btoa(String.fromCharCode(...bytes.subarray(offset, offset + 4096)));
        result = await request('/api/backup', {
          method: 'PUT', signal: lifetime.signal, body: { upload, index, data, last: offset + 4096 >= bytes.length },
        });
      }
      if (!result?.saved) throw Error();
      const pending = result.pending ? ` ${result.pending} estados esperan a que se recolecte su artículo.` : '';
      backupStatus.textContent = `Copia restaurada: ${result.restored} estados recuperados.${pending}`;
      await Promise.allSettled([loadProfile('games'), loadProfile('sources', true), loadSources()]);
      reloadEdition();
    } catch { backupStatus.textContent = 'No se pudo restaurar. Comprueba que el archivo es una copia personal válida de Noticias.'; }
    finally { importBackup.disabled = false; }
  });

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
    empty.textContent = edition === 'espana' && !sources.some(source => source.edition === edition)
      ? 'Aún no sigues ningún RSS de esta edición. Puedes elegirlos en «Mis RSS».'
      : unread ? 'Estás al día con estos titulares.' : 'No hay noticias para mostrar en esta edición.';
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
        const state = await request(`/api/articles/${encodeURIComponent(session.item.id)}/interest-reasons`, {
          method: 'PUT', body, keepalive: true,
        });
        session.item.reasons = state.reasons;
        session.item.otherReason = state.otherReason;
        session.failed = null;
        negativeStatus.textContent = '';
      } catch {
        session.failed = body;
        negativeStatus.textContent = 'No se guardaron los motivos. Reintenta al cerrar.';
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
    const art = artwork(item, eager, featured, loadArtwork);
    if (art.dataset.lazyCover) coverObserver?.observe(art);
    const text = node('div', 'story-body');
    const aside = node('div', 'kicker');
    const sourceMark = node('span', 'provider-logo');
    sourceMark.setAttribute('aria-hidden', 'true');
    sourceMark.append(node('span', '', initials));
    if (icon) picture(icon, sourceMark, eager);
    const sourceName = profiles.sources?.customFeeds?.find(feed => feed.id === item.sourceId)?.name ?? item.source;
    aside.append(sourceMark, node('span', 'source-name', sourceName), node('span', 'genre', section));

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
    if (sectionFilter.value) query.set('section', sectionFilter.value);
    if (edition === 'portada') query.set('order', order.value);
    if (append && cursor) query.set('before', cursor);
    loadingList = true;
    controlsReady();
    if (!manual) status.textContent = append ? 'Cargando más titulares…' : 'Cargando titulares…';
    try {
      const page = await request(`/api/articles?${query}`, { signal });
      if (signal.aborted) return false;
      if (!append) {
        coverObserver?.disconnect();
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
    showSections();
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
    refreshInfo.textContent = lastCheck ? `RSS · ${timeFormat.format(new Date(lastCheck * 1000))}` : '';
    const followed = sources.filter(source => source.kind === 'rss');
    select('sources-status').textContent = followed.length ? `${followed.length} RSS · ${outside} pendientes en esta edición` : 'Sin suscripciones.';
    select('sources-status').hidden = false;
    select('sources-list').replaceChildren(...followed.map(source => node('li', '', `${source.name} · ${source.error
      ?? (source.lastSuccessAt ? `última consulta ${timeFormat.format(new Date(source.lastSuccessAt * 1000))}` : 'primera consulta pendiente')}`)));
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
  sectionFilter.addEventListener('change', reloadEdition);
  refresh.addEventListener('click', () => { void refreshEdition(); });
  more.addEventListener('click', () => { void load(true); });
  showEdition();
  void load();
  void loadSources();

  return () => {
    coverObserver?.disconnect();
    if (feedbackSession) void flushReasons(feedbackSession);
    lifetime.abort();
    if (notebook.open) notebook.close();
    root.replaceChildren();
  };
}
