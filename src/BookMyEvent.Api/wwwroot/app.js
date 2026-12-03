'use strict';

/* ---------------------------------------------------------------
   Book My Event – Single-Page UI (no build step).
   Talks to the ASP.NET Core 8 API under /api using JWT Bearer.
---------------------------------------------------------------- */

const CATEGORIES = ['All', 'Workshop', 'Conference', 'Meetup', 'Hackathon', 'Webinar', 'Saved'];
const EVENT_CATEGORIES = ['Workshop', 'Conference', 'Meetup', 'Hackathon', 'Webinar', 'Networking', 'General'];

const state = {
  token: null,
  user: null,
  managed: [],
  manageFilter: 'All',
  categoryFilter: 'All',
  viewMode: 'grid',
  savedIds: new Set(),
  eventsCache: [],
};

const view = document.getElementById('view');

// ---------- helpers ----------
const esc = (s) => String(s ?? '').replace(/[&<>"']/g, (c) =>
  ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));

const fmt = (iso) => new Date(iso).toLocaleString([], { dateStyle: 'medium', timeStyle: 'short' });
const fmtPrice = (p) => (!p || Number(p) <= 0 ? 'Free' : `₹${Number(p).toFixed(0)}`);

const toLocalInput = (iso) => {
  const d = new Date(iso);
  d.setMinutes(d.getMinutes() - d.getTimezoneOffset());
  return d.toISOString().slice(0, 16);
};

const isOrganiserOrAdmin = () => state.user && (state.user.role === 'Organiser' || state.user.role === 'SuperAdmin');
const isAdmin = () => state.user && state.user.role === 'SuperAdmin';
const isParticipant = () => state.user && state.user.role === 'Participant';

function loadSession() {
  try {
    state.token = localStorage.getItem('bme_token');
    state.user = JSON.parse(localStorage.getItem('bme_user') || 'null');
    const saved = JSON.parse(localStorage.getItem('bme_saved_events') || '[]');
    state.savedIds = new Set(Array.isArray(saved) ? saved : []);
  } catch { /* storage unavailable */ }
}

function saveSession(token, user) {
  state.token = token;
  state.user = user;
  try {
    localStorage.setItem('bme_token', token);
    localStorage.setItem('bme_user', JSON.stringify(user));
  } catch { /* ignore */ }
}

function toggleSaved(eventId) {
  if (state.savedIds.has(eventId)) state.savedIds.delete(eventId);
  else state.savedIds.add(eventId);
  try { localStorage.setItem('bme_saved_events', JSON.stringify([...state.savedIds])); } catch { /* ignore */ }
}

function logout(silent) {
  state.token = null;
  state.user = null;
  try { localStorage.removeItem('bme_token'); localStorage.removeItem('bme_user'); } catch { /* ignore */ }
  if (!silent) toast('Logged out');
  location.hash = '#/login';
  route();
}

let toastTimer;
function toast(message, isError) {
  const el = document.getElementById('toast');
  el.textContent = message;
  el.className = 'toast' + (isError ? ' error' : '');
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => el.classList.add('hidden'), 3500);
}

async function api(path, opts = {}) {
  const headers = {};
  if (opts.body !== undefined) headers['Content-Type'] = 'application/json';
  if (state.token) headers.Authorization = 'Bearer ' + state.token;

  const res = await fetch('/api' + path, {
    method: opts.method || 'GET',
    headers,
    body: opts.body !== undefined ? JSON.stringify(opts.body) : undefined,
  });

  if (res.ok && opts.blob) return res.blob();

  let data = null;
  if (res.status !== 204) {
    const text = await res.text();
    try { data = text ? JSON.parse(text) : null; } catch { data = null; }
  }

  if (!res.ok) {
    if (res.status === 401 && state.token) {
      logout(true);
      throw new Error('Session expired. Please log in again.');
    }
    if (res.status === 403 && !data) throw new Error('You do not have permission to do that.');
    throw new Error((data && data.error) || `Request failed (${res.status})`);
  }
  return data;
}

const guard = (fn) => async (...args) => {
  try { await fn(...args); } catch (e) { toast(e.message, true); }
};

// ---------- modal ----------
function openModal(html, wide) {
  const card = document.getElementById('modal-card');
  card.className = 'modal-card' + (wide ? ' wide' : '');
  card.innerHTML = html;
  document.getElementById('modal').classList.remove('hidden');
}
function closeModal() {
  document.getElementById('modal').classList.add('hidden');
}

// ---------- navigation ----------
function renderNav() {
  const here = location.hash || '#/events';
  const link = (href, label) => `<a href="${href}" class="${here === href ? 'active' : ''}">${label}</a>`;
  let html = link('#/events', 'Explore Events');

  if (!state.user) {
    html += link('#/login', 'Login') + link('#/register', 'Register');
  } else {
    if (isParticipant()) html += link('#/my-bookings', 'My Passes');
    if (isOrganiserOrAdmin()) html += link('#/manage', 'Manage Events') + link('#/reports', 'Analytics');
    if (isAdmin()) html += link('#/users', 'Users');
    html += `<span class="user-chip">${esc(state.user.name)} · ${esc(state.user.role)}</span>`;
    html += `<button class="link" data-action="logout">Logout</button>`;
  }
  document.getElementById('nav').innerHTML = html;
}

const routes = {
  '/events': { render: viewEvents },
  '/login': { render: viewLogin },
  '/register': { render: viewRegister },
  '/my-bookings': { render: viewMyBookings, allow: isParticipant },
  '/manage': { render: viewManage, allow: isOrganiserOrAdmin },
  '/reports': { render: viewReports, allow: isOrganiserOrAdmin },
  '/users': { render: viewUsers, allow: isAdmin },
};

async function route() {
  const path = (location.hash || '#/events').slice(1);
  const r = routes[path] || routes['/events'];

  if (r.allow && !r.allow()) {
    location.hash = state.user ? '#/events' : '#/login';
    return;
  }
  renderNav();
  try {
    await r.render();
  } catch (e) {
    view.innerHTML = `<div class="card empty">${esc(e.message)}</div>`;
  }
}

// ---------- auth views ----------
function viewLogin() {
  view.innerHTML = `
    <div class="card auth-card">
      <h1>Sign in to Book My Event</h1>
      <p class="subtitle">Access your digital passes or manage upcoming events.</p>
      <form id="login-form">
        <label for="email">Email</label>
        <input id="email" type="email" required autocomplete="username">
        <label for="password">Password</label>
        <input id="password" type="password" required autocomplete="current-password">
        <p><button class="btn" type="submit" style="width:100%">Log in</button></p>
      </form>
      <div class="hint">
        <strong>Demo accounts</strong><br>
        Admin: <code>admin@bookmyevent.com</code> / <code>Admin@123</code><br>
        Organiser: <code>organiser@bookmyevent.com</code> / <code>Org@123</code><br>
        Participant: <code>participant@bookmyevent.com</code> / <code>Part@123</code>
      </div>
    </div>`;
}

function viewRegister() {
  view.innerHTML = `
    <div class="card auth-card">
      <h1>Create your account</h1>
      <p class="subtitle">Book seats in seconds or host your own events.</p>
      <form id="register-form">
        <label for="name">Full name</label>
        <input id="name" required minlength="2" maxlength="100">
        <label for="email">Email</label>
        <input id="email" type="email" required autocomplete="username">
        <label for="password">Password (min 6 characters)</label>
        <input id="password" type="password" required minlength="6" autocomplete="new-password">
        <label for="role">I want to</label>
        <select id="role">
          <option value="Participant">Attend events (Participant)</option>
          <option value="Organiser">Host events (Organiser)</option>
        </select>
        <p><button class="btn" type="submit" style="width:100%">Create Account</button></p>
      </form>
    </div>`;
}

// ---------- events discovery ----------
async function viewEvents() {
  view.innerHTML = `
    <div id="hero-slot"></div>
    <div class="row between" style="margin-bottom:12px">
      <div>
        <h1>Discover Upcoming Events</h1>
        <p class="subtitle" style="margin-bottom:0">Filter by category, save favorites, and reserve your digital pass.</p>
      </div>
      <div class="row">
        <input id="search" placeholder="Search title, venue, category…" style="width:240px">
        <div class="view-toggle">
          <button type="button" data-action="view-mode" data-mode="grid" class="${state.viewMode === 'grid' ? 'active' : ''}">Grid</button>
          <button type="button" data-action="view-mode" data-mode="list" class="${state.viewMode === 'list' ? 'active' : ''}">List</button>
        </div>
      </div>
    </div>
    <div class="toolbar">
      <div class="pills" id="cat-pills"></div>
    </div>
    <div id="event-grid"></div>`;

  renderCategoryPills();

  let timer;
  document.getElementById('search').addEventListener('input', (e) => {
    clearTimeout(timer);
    timer = setTimeout(guard(() => loadEventGrid(e.target.value)), 280);
  });
  await loadEventGrid('');
}

function renderCategoryPills() {
  const el = document.getElementById('cat-pills');
  if (!el) return;
  el.innerHTML = CATEGORIES.map((c) => {
    const label = c === 'Saved' ? `Saved ★ (${state.savedIds.size})` : c;
    return `<button type="button" class="pill ${state.categoryFilter === c ? 'active' : ''}" data-action="filter-cat" data-cat="${c}">${esc(label)}</button>`;
  }).join('');
}

async function loadEventGrid(search) {
  const grid = document.getElementById('event-grid');
  const heroSlot = document.getElementById('hero-slot');
  const params = new URLSearchParams();
  if (search) params.set('search', search);
  if (state.categoryFilter !== 'All' && state.categoryFilter !== 'Saved') {
    params.set('category', state.categoryFilter);
  }
  const qs = params.toString() ? `?${params.toString()}` : '';
  let events = await api('/events' + qs);
  state.eventsCache = events;

  if (state.categoryFilter === 'Saved') {
    events = events.filter((e) => state.savedIds.has(e.id));
  }

  const booked = new Set();
  if (isParticipant()) {
    const mine = await api('/bookings/my');
    mine.filter((b) => b.status === 'Confirmed').forEach((b) => booked.add(b.eventId));
  }

  // Spotlight hero for next available event when viewing All without search
  if (heroSlot) {
    const spotlight = events.find((e) => e.seatsLeft > 0) || events[0];
    if (spotlight && !search && state.categoryFilter === 'All') {
      heroSlot.innerHTML = `
        <div class="hero">
          <div>
            <span class="hero-tag">Featured Next · ${esc(spotlight.category)}</span>
            <h2>${esc(spotlight.title)}</h2>
            <p>${esc(spotlight.description)}</p>
            <div class="hero-meta">
              <span>📅 ${esc(fmt(spotlight.startDate))}</span>
              <span>📍 ${esc(spotlight.venue)}</span>
              <span>🎟️ ${esc(fmtPrice(spotlight.ticketPrice))}</span>
              <span>💺 ${spotlight.seatsLeft} / ${spotlight.capacity} seats left</span>
            </div>
          </div>
          <div>
            <button class="btn" data-action="details" data-id="${spotlight.id}">View Details</button>
          </div>
        </div>`;
    } else {
      heroSlot.innerHTML = '';
    }
  }

  if (!events.length) {
    grid.className = '';
    grid.innerHTML = '<div class="card empty">No matching events found. Try another filter or search term.</div>';
    return;
  }

  grid.className = state.viewMode === 'list' ? 'list-view' : 'grid';
  grid.innerHTML = events.map((e) => {
    const pct = Math.min(100, Math.round((100 * e.confirmedCount) / e.capacity));
    const full = e.seatsLeft === 0;
    const isSaved = state.savedIds.has(e.id);
    const isFree = !e.ticketPrice || Number(e.ticketPrice) <= 0;

    let action;
    if (!state.user) action = `<a class="btn small" href="#/login">Log in to book</a>`;
    else if (!isParticipant()) action = `<button class="btn secondary small" data-action="details" data-id="${e.id}">Details</button>`;
    else if (booked.has(e.id)) action = `<button class="btn secondary small" disabled>✓ Pass Reserved</button>`;
    else if (full) action = `<button class="btn small" disabled>Sold out</button>`;
    else action = `<button class="btn small" data-action="book" data-id="${e.id}">Reserve Seat</button>`;

    return `
      <div class="card event-card">
        <div class="row between">
          <div class="row" style="gap:6px">
            <span class="cat-tag">${esc(e.category)}</span>
            <span class="price-tag ${isFree ? 'free' : ''}">${esc(fmtPrice(e.ticketPrice))}</span>
          </div>
          <button type="button" class="star-btn ${isSaved ? 'saved' : ''}" data-action="toggle-save" data-id="${e.id}" title="Save event">
            ${isSaved ? '★ Saved' : '☆ Save'}
          </button>
        </div>
        <h3 data-action="details" data-id="${e.id}">${esc(e.title)}</h3>
        <div class="meta">📅 ${esc(fmt(e.startDate))} · 📍 ${esc(e.venue)}<br>👤 Hosted by ${esc(e.organiserName)}</div>
        <div class="desc">${esc(e.description)}</div>
        <div style="min-width:180px">
          <div class="bar ${full ? 'full' : ''}"><div style="width:${pct}%"></div></div>
          <div class="meta" style="margin-top:4px">${full ? 'No seats left' : `${e.seatsLeft} of ${e.capacity} seats left`}</div>
        </div>
        <div class="row between">
          <button type="button" class="btn secondary small" data-action="details" data-id="${e.id}">Details</button>
          ${action}
        </div>
      </div>`;
  }).join('');
}

async function openEventDetails(id) {
  const e = state.eventsCache.find((x) => x.id === id) || await api(`/events/${id}`);
  const isFree = !e.ticketPrice || Number(e.ticketPrice) <= 0;
  openModal(`
    <div class="row between">
      <div class="row" style="gap:6px">
        <span class="cat-tag">${esc(e.category)}</span>
        <span class="price-tag ${isFree ? 'free' : ''}">${esc(fmtPrice(e.ticketPrice))}</span>
      </div>
      <button type="button" class="btn secondary small" data-action="close-modal">✕</button>
    </div>
    <h2 style="margin-top:12px">${esc(e.title)}</h2>
    <p class="meta">
      📅 <strong>Starts:</strong> ${esc(fmt(e.startDate))}<br>
      🏁 <strong>Ends:</strong> ${esc(fmt(e.endDate))}<br>
      📍 <strong>Venue:</strong> ${esc(e.venue)}<br>
      👤 <strong>Organiser:</strong> ${esc(e.organiserName)}<br>
      💺 <strong>Availability:</strong> ${e.seatsLeft} of ${e.capacity} seats remaining
    </p>
    <p>${esc(e.description || 'No additional description provided.')}</p>
    <div class="row between" style="margin-top:18px">
      <button type="button" class="btn secondary" data-action="close-modal">Close</button>
      ${isParticipant() && e.seatsLeft > 0 ? `<button type="button" class="btn" data-action="book" data-id="${e.id}">Reserve Seat</button>` : ''}
    </div>`);
}

// ---------- participant bookings + digital ticket pass ----------
async function viewMyBookings() {
  const list = await api('/bookings/my');
  view.innerHTML = `
    <h1>My Event Passes</h1>
    <p class="subtitle">View your digital ticket passes or cancel upcoming reservations.</p>
    ${list.length ? `
      <div class="table-wrap"><table>
        <thead><tr><th>Pass Code</th><th>Event</th><th>Category</th><th>Venue</th><th>Starts</th><th>Price</th><th>Status</th><th></th></tr></thead>
        <tbody>
          ${list.map((b) => {
            const canCancel = b.status === 'Confirmed' && new Date(b.eventStart) > new Date();
            const isConfirmed = b.status === 'Confirmed';
            return `<tr>
              <td><code>${esc(b.bookingCode || 'BME-' + b.id)}</code></td>
              <td><strong>${esc(b.eventTitle)}</strong></td>
              <td><span class="cat-tag">${esc(b.category)}</span></td>
              <td>${esc(b.venue)}</td>
              <td>${esc(fmt(b.eventStart))}</td>
              <td>${esc(fmtPrice(b.ticketPrice))}</td>
              <td><span class="badge ${esc(b.status)}">${esc(b.status)}</span></td>
              <td class="actions">
                ${isConfirmed ? `<button class="btn small" data-action="ticket-pass" data-booking='${esc(JSON.stringify(b))}'>Ticket Pass</button>` : ''}
                ${canCancel ? `<button class="btn danger small" data-action="cancel-booking" data-id="${b.id}">Cancel</button>` : ''}
              </td>
            </tr>`;
          }).join('')}
        </tbody>
      </table></div>` : '<div class="card empty">You have no bookings yet. <a href="#/events">Explore events</a>.</div>'}`;
}

function openTicketPass(b) {
  openModal(`
    <div class="ticket-pass">
      <div class="ticket-head">
        <div>
          <div style="font-size:0.75rem;text-transform:uppercase;color:var(--muted);font-weight:700">Book My Event · Digital Pass</div>
          <h2 style="margin:4px 0 0">${esc(b.eventTitle)}</h2>
        </div>
        <span class="ticket-code">${esc(b.bookingCode || 'BME-' + b.id)}</span>
      </div>
      <div class="two" style="font-size:0.9rem">
        <div><strong>Attendee:</strong><br>${esc(state.user ? state.user.name : 'Participant')}</div>
        <div><strong>Status:</strong><br><span class="badge ${esc(b.status)}">${esc(b.status)}</span></div>
        <div><strong>Date &amp; Time:</strong><br>${esc(fmt(b.eventStart))}</div>
        <div><strong>Venue:</strong><br>${esc(b.venue)}</div>
        <div><strong>Category:</strong><br>${esc(b.category)}</div>
        <div><strong>Ticket Tier:</strong><br>${esc(fmtPrice(b.ticketPrice))}</div>
      </div>
    </div>
    <div class="row between no-print" style="margin-top:16px">
      <button type="button" class="btn secondary" data-action="close-modal">Close</button>
      <button type="button" class="btn" onclick="window.print()">Print / Save Pass</button>
    </div>`);
}

// ---------- organiser / admin management ----------
async function viewManage() {
  state.managed = await api('/events/manage');
  const filtered = state.manageFilter === 'All'
    ? state.managed
    : state.managed.filter((e) => e.status === state.manageFilter);

  view.innerHTML = `
    <div class="row between">
      <div><h1>Manage Events</h1><p class="subtitle">Create, publish, and track seat capacity across your events.</p></div>
      <button class="btn" data-action="new-event">+ Create Event</button>
    </div>
    <div class="pills" style="margin-bottom:16px">
      ${['All', 'Published', 'Draft', 'Cancelled'].map((s) =>
        `<button type="button" class="pill ${state.manageFilter === s ? 'active' : ''}" data-action="manage-filter" data-status="${s}">${s}</button>`
      ).join('')}
    </div>
    ${filtered.length ? `
      <div class="table-wrap"><table>
        <thead><tr><th>Title</th><th>Category</th><th>Starts</th><th>Price</th><th>Booked</th><th>Status</th><th>Actions</th></tr></thead>
        <tbody>
          ${filtered.map((e) => `<tr>
            <td><strong>${esc(e.title)}</strong>${isAdmin() ? `<br><span class="meta">by ${esc(e.organiserName)}</span>` : ''}</td>
            <td><span class="cat-tag">${esc(e.category)}</span></td>
            <td>${esc(fmt(e.startDate))}</td>
            <td>${esc(fmtPrice(e.ticketPrice))}</td>
            <td>${e.confirmedCount} / ${e.capacity}</td>
            <td><span class="badge ${esc(e.status)}">${esc(e.status)}</span></td>
            <td class="actions">
              ${e.status !== 'Cancelled' ? `<button class="btn secondary small" data-action="edit-event" data-id="${e.id}">Edit</button>` : ''}
              ${e.status === 'Draft' ? `<button class="btn small" data-action="publish-event" data-id="${e.id}">Publish</button>` : ''}
              <button class="btn secondary small" data-action="participants" data-id="${e.id}">Attendees</button>
              ${e.status !== 'Cancelled' ? `<button class="btn danger small" data-action="cancel-event" data-id="${e.id}">Cancel</button>` : ''}
              ${e.confirmedCount === 0 ? `<button class="btn danger small" data-action="delete-event" data-id="${e.id}">Delete</button>` : ''}
            </td>
          </tr>`).join('')}
        </tbody>
      </table></div>` : '<div class="card empty">No events match this filter.</div>'}`;
}

function openEventForm(ev) {
  const editing = !!ev;
  const start = ev ? toLocalInput(ev.startDate) : toLocalInput(new Date(Date.now() + 7 * 86400e3).toISOString());
  const end = ev ? toLocalInput(ev.endDate) : toLocalInput(new Date(Date.now() + 7 * 86400e3 + 3 * 3600e3).toISOString());
  const selectedCat = ev ? ev.category : 'Workshop';

  openModal(`
    <h2>${editing ? 'Edit Event' : 'Create New Event'}</h2>
    <form id="event-form" data-id="${editing ? ev.id : ''}">
      <label for="f-title">Title</label>
      <input id="f-title" required maxlength="200" value="${esc(ev ? ev.title : '')}">
      <div class="two">
        <div>
          <label for="f-cat">Category</label>
          <select id="f-cat">
            ${EVENT_CATEGORIES.map((c) => `<option value="${c}" ${c === selectedCat ? 'selected' : ''}>${c}</option>`).join('')}
          </select>
        </div>
        <div>
          <label for="f-price">Ticket Price (0 = Free)</label>
          <input id="f-price" type="number" min="0" max="1000000" step="1" value="${ev ? ev.ticketPrice : 0}">
        </div>
      </div>
      <label for="f-venue">Venue</label>
      <input id="f-venue" required maxlength="200" value="${esc(ev ? ev.venue : '')}">
      <div class="row between" style="margin-top:12px">
        <label for="f-desc" style="margin:0">Description</label>
        <button type="button" class="btn secondary small" data-action="ai-describe">✨ Write with AI</button>
      </div>
      <textarea id="f-desc" maxlength="2000">${esc(ev ? ev.description : '')}</textarea>
      <div class="two">
        <div><label for="f-start">Start</label><input id="f-start" type="datetime-local" required value="${start}"></div>
        <div><label for="f-end">End</label><input id="f-end" type="datetime-local" required value="${end}"></div>
      </div>
      <label for="f-cap">Capacity</label>
      <input id="f-cap" type="number" min="1" max="100000" required value="${ev ? ev.capacity : 50}">
      <div class="row between" style="margin-top:18px">
        <button type="button" class="btn secondary" data-action="close-modal">Cancel</button>
        <button type="submit" class="btn">${editing ? 'Save Changes' : 'Save Draft'}</button>
      </div>
    </form>`);
}

async function openParticipants(eventId) {
  const ev = state.managed.find((x) => x.id === eventId);
  const list = await api(`/reports/events/${eventId}/participants`);
  openModal(`
    <div class="row between">
      <h2>Attendees · ${esc(ev ? ev.title : '')}</h2>
      <button class="btn secondary small" data-action="export-csv" data-id="${eventId}">Download CSV</button>
    </div>
    ${list.length ? `
      <div class="table-wrap"><table>
        <thead><tr><th>Pass Code</th><th>Name</th><th>Email</th><th>Status</th><th>Booked At</th></tr></thead>
        <tbody>
          ${list.map((p) => `<tr>
            <td><code>${esc(p.bookingCode || 'BME-' + p.bookingId)}</code></td>
            <td>${esc(p.name)}</td><td>${esc(p.email)}</td>
            <td><span class="badge ${esc(p.status)}">${esc(p.status)}</span></td>
            <td>${esc(fmt(p.bookedAt))}</td>
          </tr>`).join('')}
        </tbody>
      </table></div>` : '<p class="empty">No registrations yet.</p>'}
    <p style="text-align:right;margin-bottom:0"><button class="btn secondary" data-action="close-modal">Close</button></p>`, true);
}

// ---------- reports ----------
async function viewReports() {
  const r = await api('/reports/summary');
  view.innerHTML = `
    <div class="row between">
      <div><h1>Event Analytics</h1><p class="subtitle">Live registration velocity and seat capacity breakdown.</p></div>
      <button class="btn secondary" data-action="ai-insights">✨ AI Analytics Brief</button>
    </div>
    <div id="ai-insights-box"></div>
    <div class="stats">
      <div class="stat"><div class="num">${r.totalEvents}</div><div class="lbl">Total Events</div></div>
      <div class="stat"><div class="num">${r.publishedEvents}</div><div class="lbl">Published</div></div>
      <div class="stat"><div class="num">${r.totalConfirmedBookings}</div><div class="lbl">Confirmed Passes</div></div>
      <div class="stat"><div class="num">${r.totalCancelledBookings}</div><div class="lbl">Cancelled</div></div>
      ${r.totalUsers !== null ? `<div class="stat"><div class="num">${r.totalUsers}</div><div class="lbl">Registered Users</div></div>` : ''}
    </div>
    ${r.events.length ? `
      <div class="table-wrap"><table>
        <thead><tr><th>Event</th><th>Category</th><th>Status</th><th>Price</th><th>Confirmed</th><th>Capacity</th><th>Fill %</th></tr></thead>
        <tbody>
          ${r.events.map((e) => `<tr>
            <td><strong>${esc(e.title)}</strong></td>
            <td><span class="cat-tag">${esc(e.category)}</span></td>
            <td><span class="badge ${esc(e.status)}">${esc(e.status)}</span></td>
            <td>${esc(fmtPrice(e.ticketPrice))}</td>
            <td>${e.confirmed}</td><td>${e.capacity}</td>
            <td style="min-width:130px"><div class="bar"><div style="width:${e.fillPercent}%"></div></div><span class="meta">${e.fillPercent}%</span></td>
          </tr>`).join('')}
        </tbody>
      </table></div>` : '<div class="card empty">No events to report on yet.</div>'}`;
}

// ---------- users (SuperAdmin) ----------
async function viewUsers() {
  const users = await api('/users');
  view.innerHTML = `
    <h1>User Management</h1>
    <p class="subtitle">Assign platform roles or deactivate accounts.</p>
    <div class="table-wrap"><table>
      <thead><tr><th>Name</th><th>Email</th><th>Role</th><th>Status</th><th></th></tr></thead>
      <tbody>
        ${users.map((u) => {
          const self = u.id === state.user.id;
          return `<tr>
            <td>${esc(u.name)}</td><td>${esc(u.email)}</td>
            <td>
              <select data-action="change-role" data-id="${u.id}" ${self ? 'disabled' : ''}>
                ${['Participant', 'Organiser', 'SuperAdmin'].map((r) => `<option value="${r}" ${u.role === r ? 'selected' : ''}>${r}</option>`).join('')}
              </select>
            </td>
            <td><span class="badge ${u.isActive ? 'Published' : 'Cancelled'}">${u.isActive ? 'Active' : 'Disabled'}</span></td>
            <td>${self ? '<span class="meta">You</span>' : `<button class="btn secondary small" data-action="toggle-active" data-id="${u.id}" data-active="${!u.isActive}">${u.isActive ? 'Disable' : 'Enable'}</button>`}</td>
          </tr>`;
        }).join('')}
      </tbody>
    </table></div>`;
}

// ---------- event delegation ----------
document.addEventListener('click', guard(async (e) => {
  if (e.target.id === 'modal') { closeModal(); return; }
  const btn = e.target.closest('[data-action]');
  if (!btn) return;

  const action = btn.dataset.action;
  const id = Number(btn.dataset.id);

  if (action === 'logout') return logout();
  if (action === 'close-modal') return closeModal();

  if (action === 'filter-cat') {
    state.categoryFilter = btn.dataset.cat;
    renderCategoryPills();
    return loadEventGrid(document.getElementById('search')?.value || '');
  }
  if (action === 'view-mode') {
    state.viewMode = btn.dataset.mode;
    return viewEvents();
  }
  if (action === 'toggle-save') {
    toggleSaved(id);
    renderCategoryPills();
    return loadEventGrid(document.getElementById('search')?.value || '');
  }
  if (action === 'details') return openEventDetails(id);
  if (action === 'ticket-pass') {
    const b = JSON.parse(btn.dataset.booking);
    return openTicketPass(b);
  }
  if (action === 'manage-filter') {
    state.manageFilter = btn.dataset.status;
    return viewManage();
  }

  if (action === 'book') {
    const b = await api('/bookings', { method: 'POST', body: { eventId: id } });
    closeModal();
    toast(`Seat reserved! Pass code: ${b.bookingCode}`);
    return route();
  }
  if (action === 'cancel-booking') {
    if (!confirm('Cancel this reservation?')) return;
    await api(`/bookings/${id}`, { method: 'DELETE' });
    toast('Booking cancelled');
    return viewMyBookings();
  }
  if (action === 'new-event') return openEventForm(null);
  if (action === 'edit-event') return openEventForm(state.managed.find((x) => x.id === id));
  if (action === 'publish-event') {
    await api(`/events/${id}/publish`, { method: 'POST' });
    toast('Event published');
    return viewManage();
  }
  if (action === 'cancel-event') {
    if (!confirm('Cancel this event and release all confirmed passes?')) return;
    await api(`/events/${id}/cancel`, { method: 'POST' });
    toast('Event cancelled');
    return viewManage();
  }
  if (action === 'delete-event') {
    if (!confirm('Delete this draft event permanently?')) return;
    await api(`/events/${id}`, { method: 'DELETE' });
    toast('Event deleted');
    return viewManage();
  }
  if (action === 'participants') return openParticipants(id);
  if (action === 'export-csv') {
    const blob = await api(`/reports/events/${id}/participants/export`, { blob: true });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url; a.download = `event-${id}-participants.csv`; a.click();
    URL.revokeObjectURL(url);
    return;
  }
  if (action === 'toggle-active') {
    await api(`/users/${id}/active`, { method: 'PUT', body: { isActive: btn.dataset.active === 'true' } });
    toast('User status updated');
    return viewUsers();
  }
  if (action === 'ai-describe') {
    const title = document.getElementById('f-title').value.trim();
    if (!title) return toast('Enter an event title first.', true);
    const venue = document.getElementById('f-venue').value.trim();
    btn.disabled = true; btn.textContent = 'Writing…';
    try {
      const res = await api('/ai/describe', { method: 'POST', body: { title, venue } });
      document.getElementById('f-desc').value = res.text;
      toast(res.source === 'gemini' ? 'Generated with Gemini' : 'Generated (offline mode)');
    } finally { btn.disabled = false; btn.textContent = '✨ Write with AI'; }
    return;
  }
  if (action === 'ai-insights') {
    const box = document.getElementById('ai-insights-box');
    btn.disabled = true; btn.textContent = 'Analysing…';
    try {
      const res = await api('/ai/insights');
      box.innerHTML = `<div class="card ai-card"><strong>Bookie AI Insights</strong> <span class="badge">${esc(res.source)}</span><p style="white-space:pre-line;margin:8px 0 0">${esc(res.text)}</p></div>`;
    } finally { btn.disabled = false; btn.textContent = '✨ AI Analytics Brief'; }
  }
}));

document.addEventListener('change', guard(async (e) => {
  const el = e.target;
  if (el.dataset.action === 'change-role') {
    await api(`/users/${el.dataset.id}/role`, { method: 'PUT', body: { role: el.value } });
    toast('Role updated');
  }
}));

document.addEventListener('submit', guard(async (e) => {
  e.preventDefault();
  const f = e.target;

  if (f.id === 'login-form') {
    const res = await api('/auth/login', {
      method: 'POST',
      body: { email: f.email.value, password: f.password.value },
    });
    saveSession(res.token, res.user);
    toast('Welcome back, ' + res.user.name);
    location.hash = '#/events';
    return route();
  }

  if (f.id === 'register-form') {
    const res = await api('/auth/register', {
      method: 'POST',
      body: { name: f.name.value, email: f.email.value, password: f.password.value, role: f.role.value },
    });
    saveSession(res.token, res.user);
    toast('Account created!');
    location.hash = '#/events';
    return route();
  }

  if (f.id === 'event-form') {
    const body = {
      title: document.getElementById('f-title').value,
      category: document.getElementById('f-cat').value,
      ticketPrice: Number(document.getElementById('f-price').value || 0),
      venue: document.getElementById('f-venue').value,
      description: document.getElementById('f-desc').value,
      startDate: new Date(document.getElementById('f-start').value).toISOString(),
      endDate: new Date(document.getElementById('f-end').value).toISOString(),
      capacity: Number(document.getElementById('f-cap').value),
    };
    const id = f.dataset.id;
    await api(id ? `/events/${id}` : '/events', { method: id ? 'PUT' : 'POST', body });
    closeModal();
    toast(id ? 'Event updated' : 'Draft created');
    return viewManage();
  }
}));

// ---------- Bookie AI Concierge Widget ----------
const chatHistory = [];
(function mountChatWidget() {
  const fab = document.createElement('button');
  fab.className = 'chat-fab no-print';
  fab.textContent = '✨ Ask Bookie AI';

  const panel = document.createElement('div');
  panel.className = 'chat-panel hidden no-print';
  panel.innerHTML = `
    <div class="chat-head">
      <strong>Bookie · Event Concierge</strong>
      <button type="button" class="link" aria-label="Close">✕</button>
    </div>
    <div class="chat-quick">
      <button type="button" data-q="Which events are free?">Free events</button>
      <button type="button" data-q="What events have open seats?">Open seats</button>
      <button type="button" data-q="Any upcoming workshops?">Workshops</button>
    </div>
    <div class="chat-log">
      <div class="bubble assistant">Hi! I'm Bookie. Ask me about upcoming events, ticket prices, or available seats.</div>
    </div>
    <form class="chat-form">
      <input placeholder="Ask about events…" maxlength="500" required>
      <button class="btn small" type="submit">Send</button>
    </form>`;

  document.body.append(fab, panel);
  const log = panel.querySelector('.chat-log');
  const input = panel.querySelector('input');

  const toggle = () => { panel.classList.toggle('hidden'); if (!panel.classList.contains('hidden')) input.focus(); };
  fab.onclick = toggle;
  panel.querySelector('.chat-head .link').onclick = toggle;

  const add = (role, text) => {
    const b = document.createElement('div');
    b.className = 'bubble ' + role;
    b.textContent = text;
    log.appendChild(b);
    log.scrollTop = log.scrollHeight;
    return b;
  };

  async function sendQuestion(msg) {
    if (!msg) return;
    add('user', msg);
    const thinking = add('assistant', 'Thinking…');
    try {
      const res = await api('/ai/chat', { method: 'POST', body: { message: msg, history: chatHistory.slice(-6) } });
      thinking.textContent = res.text;
      chatHistory.push({ role: 'user', text: msg }, { role: 'assistant', text: res.text });
    } catch (err) {
      thinking.textContent = err.message;
    }
  }

  panel.querySelectorAll('.chat-quick button').forEach((qBtn) => {
    qBtn.onclick = () => sendQuestion(qBtn.dataset.q);
  });

  panel.querySelector('form').onsubmit = async (e) => {
    e.preventDefault();
    const msg = input.value.trim();
    if (!msg) return;
    input.value = '';
    await sendQuestion(msg);
  };
})();

// ---------- boot ----------
window.addEventListener('hashchange', route);
loadSession();
route();
