// Family AI chat client. All AI calls go through authenticated server endpoints;
// no provider keys ever exist in the browser.
const app = document.getElementById('fa-app');
if (app) init(app);

function init(root) {
  const csrf = root.dataset.csrf;
  const chatAvailable = root.dataset.chatAvailable === 'true';
  const ttsAvailable = root.dataset.ttsAvailable === 'true';
  const liveAvailable = root.dataset.liveAvailable === 'true';

  const els = {
    aside: document.getElementById('fa-aside'),
    personalities: document.getElementById('fa-personalities'),
    modes: [...root.querySelectorAll('.fa-mode')],
    start: document.getElementById('fa-start'),
    conversations: document.getElementById('fa-conversations'),
    conversationsEmpty: document.getElementById('fa-conversations-empty'),
    chatEmpty: document.getElementById('fa-chat-empty'),
    chat: document.getElementById('fa-chat'),
    chatTitle: document.getElementById('fa-chat-title'),
    messages: document.getElementById('fa-messages'),
    form: document.getElementById('fa-input-form'),
    text: document.getElementById('fa-input-text'),
    send: document.getElementById('fa-send'),
    stop: document.getElementById('fa-stop'),
    back: document.getElementById('fa-back'),
    del: document.getElementById('fa-delete'),
    livePanel: document.getElementById('fa-live-panel'),
    liveStatus: document.getElementById('fa-live-status'),
    liveConnect: document.getElementById('fa-live-connect'),
    liveMute: document.getElementById('fa-live-mute'),
    liveEnd: document.getElementById('fa-live-end'),
  };

  const state = {
    mode: 'Individual',
    personalityId: null,
    conversationId: null,
    sending: false,
    abort: null,
    audio: null,
    liveSession: null,
  };

  const api = {
    async request(path, options = {}) {
      const response = await fetch(`/apps/family-ai/api${path}`, {
        headers: {
          'Content-Type': 'application/json',
          'X-CSRF-TOKEN': csrf,
        },
        credentials: 'same-origin',
        ...options,
      });
      if (response.status === 204) return null;
      const data = await response.json().catch(() => null);
      if (!response.ok) {
        throw new Error(data?.error || 'Något gick fel. Försök igen.');
      }
      return data;
    },
  };

  // ----- Mode & personality selection -----
  function personalityRequired() {
    return state.mode === 'Individual' || state.mode === 'Live';
  }

  function updateStartButton() {
    if (!els.start) return;
    const ok = !personalityRequired() || state.personalityId;
    els.start.disabled = !ok;
    els.start.textContent = state.mode === 'Live' ? 'Starta live-samtal' : 'Starta samtal';
  }

  els.modes.forEach((btn) => {
    btn.addEventListener('click', () => {
      if (btn.disabled) return;
      els.modes.forEach((b) => b.classList.toggle('is-active', b === btn));
      state.mode = btn.dataset.mode;
      const needsPersonality = personalityRequired();
      els.personalities?.classList.toggle('is-muted', !needsPersonality);
      updateStartButton();
    });
  });

  els.personalities?.querySelectorAll('.fa-personality').forEach((btn) => {
    btn.addEventListener('click', () => {
      const selected = btn.getAttribute('aria-selected') === 'true';
      els.personalities.querySelectorAll('.fa-personality').forEach((b) => b.setAttribute('aria-selected', 'false'));
      if (!selected) {
        btn.setAttribute('aria-selected', 'true');
        state.personalityId = btn.dataset.id;
      } else {
        state.personalityId = null;
      }
      updateStartButton();
    });
  });

  // ----- Conversations list -----
  async function loadConversations() {
    try {
      const list = await api.request('/conversations');
      els.conversations.innerHTML = '';
      els.conversationsEmpty.hidden = list.length > 0;
      for (const c of list) {
        const li = document.createElement('li');
        const btn = document.createElement('button');
        btn.type = 'button';
        btn.className = 'fa-conversation';
        btn.textContent = c.title;
        btn.addEventListener('click', () => openConversation(c.id, c.title, c.mode));
        li.appendChild(btn);
        els.conversations.appendChild(li);
      }
    } catch { /* list is non-critical */ }
  }

  // ----- Chat rendering -----
  function renderMessage(m) {
    const row = document.createElement('div');
    row.className = `msg ${m.role === 'user' ? 'msg-user' : 'msg-ai'}`;

    if (m.role === 'assistant') {
      const avatar = document.createElement('span');
      avatar.className = 'avatar avatar-sm';
      avatar.style.setProperty('--avatar-color', m.personalityColor || '#888');
      avatar.textContent = m.personalityInitials || 'AI';
      row.appendChild(avatar);
    }

    const bubble = document.createElement('div');
    bubble.className = 'msg-bubble';

    if (m.role === 'assistant') {
      const name = document.createElement('div');
      name.className = 'msg-name';
      name.textContent = m.personalityName || 'AI';
      const aiBadge = document.createElement('span');
      aiBadge.className = 'badge badge-ai';
      aiBadge.textContent = 'AI';
      name.appendChild(aiBadge);
      bubble.appendChild(name);
    }

    const content = document.createElement('div');
    content.className = 'msg-content';
    content.textContent = m.content;
    bubble.appendChild(content);

    if (m.role === 'assistant' && m.hasVoice && ttsAvailable) {
      const play = document.createElement('button');
      play.type = 'button';
      play.className = 'msg-play';
      play.setAttribute('aria-label', 'Spela upp');
      play.innerHTML = '<svg class="icon" aria-hidden="true"><use href="/icons/sprite.svg#play"/></svg>';
      play.addEventListener('click', () => playMessage(m.id, play));
      bubble.appendChild(play);
    }

    row.appendChild(bubble);
    els.messages.appendChild(row);
  }

  function showTyping() {
    const el = document.createElement('div');
    el.className = 'msg msg-ai msg-typing';
    el.id = 'fa-typing';
    el.innerHTML = '<div class="msg-bubble"><span class="typing"><span></span><span></span><span></span></span></div>';
    els.messages.appendChild(el);
    scrollToEnd();
  }

  function hideTyping() {
    document.getElementById('fa-typing')?.remove();
  }

  function scrollToEnd() {
    els.messages.scrollTop = els.messages.scrollHeight;
  }

  function showError(message) {
    const el = document.createElement('div');
    el.className = 'alert alert-error msg-error';
    el.setAttribute('role', 'alert');
    el.textContent = message;
    els.messages.appendChild(el);
    scrollToEnd();
  }

  async function openConversation(id, title, mode) {
    stopLive();
    state.conversationId = id;
    els.chatEmpty.hidden = true;
    els.chat.hidden = false;
    els.chatTitle.textContent = title;
    els.messages.innerHTML = '';
    const isLive = mode === 'Live';
    els.livePanel.hidden = !isLive;
    els.form.hidden = isLive;
    root.classList.add('fa-chat-open');
    try {
      const messages = await api.request(`/conversations/${id}/messages`);
      messages.forEach(renderMessage);
      scrollToEnd();
    } catch (e) {
      showError(e.message);
    }
    els.text?.focus();
  }

  // ----- Start conversation -----
  els.start?.addEventListener('click', async () => {
    try {
      els.start.disabled = true;
      if (state.mode === 'Live') {
        await startLive();
        return;
      }
      const created = await api.request('/conversations', {
        method: 'POST',
        body: JSON.stringify({ mode: state.mode, personalityId: state.personalityId }),
      });
      await loadConversations();
      await openConversation(created.id, created.title, created.mode);
    } catch (e) {
      alert(e.message);
    } finally {
      els.start.disabled = false;
      updateStartButton();
    }
  });

  // ----- Sending messages -----
  els.form?.addEventListener('submit', async (ev) => {
    ev.preventDefault();
    if (state.sending || !state.conversationId || !chatAvailable) return;
    const text = els.text.value.trim();
    if (!text) return;

    state.sending = true;
    state.abort = new AbortController();
    els.send.hidden = true;
    els.stop.hidden = false;
    els.text.value = '';
    autoGrow();

    renderMessage({ role: 'user', content: text });
    showTyping();
    scrollToEnd();

    try {
      const messages = await api.request(`/conversations/${state.conversationId}/messages`, {
        method: 'POST',
        body: JSON.stringify({ text }),
        signal: state.abort.signal,
      });
      hideTyping();
      // First returned message is the user's own (already rendered locally).
      messages.filter((m) => m.role === 'assistant').forEach(renderMessage);
      scrollToEnd();
      loadConversations();
    } catch (e) {
      hideTyping();
      if (e.name !== 'AbortError') showError(e.message);
      else showError('Avbrutet.');
    } finally {
      state.sending = false;
      els.send.hidden = false;
      els.stop.hidden = true;
    }
  });

  els.stop?.addEventListener('click', () => state.abort?.abort());

  els.text?.addEventListener('keydown', (ev) => {
    if (ev.key === 'Enter' && !ev.shiftKey) {
      ev.preventDefault();
      els.form.requestSubmit();
    }
  });

  function autoGrow() {
    els.text.style.height = 'auto';
    els.text.style.height = `${Math.min(els.text.scrollHeight, 160)}px`;
  }
  els.text?.addEventListener('input', autoGrow);

  // ----- Delete / back -----
  els.del?.addEventListener('click', async () => {
    if (!state.conversationId) return;
    if (!confirm('Vill du radera det här samtalet? Detta kan inte ångras.')) return;
    try {
      await api.request(`/conversations/${state.conversationId}`, { method: 'DELETE' });
      state.conversationId = null;
      els.chat.hidden = true;
      els.chatEmpty.hidden = false;
      root.classList.remove('fa-chat-open');
      loadConversations();
    } catch (e) {
      alert(e.message);
    }
  });

  els.back?.addEventListener('click', () => {
    stopLive();
    root.classList.remove('fa-chat-open');
    els.chat.hidden = true;
    els.chatEmpty.hidden = false;
    state.conversationId = null;
  });

  // ----- Audio playback (TTS via server; handles autoplay restrictions gracefully) -----
  async function playMessage(messageId, button) {
    try {
      if (state.audio) {
        state.audio.pause();
        state.audio = null;
      }
      button.disabled = true;
      const response = await fetch(`/apps/family-ai/api/messages/${messageId}/audio`, {
        credentials: 'same-origin',
      });
      if (!response.ok) {
        throw new Error(response.status === 429
          ? 'Dagens röstkvot är slut.'
          : 'Uppspelningen misslyckades.');
      }
      const blob = await response.blob();
      const url = URL.createObjectURL(blob);
      state.audio = new Audio(url);
      state.audio.addEventListener('ended', () => URL.revokeObjectURL(url));
      await state.audio.play();
    } catch (e) {
      alert(e.message || 'Ljudet kunde inte spelas upp.');
    } finally {
      button.disabled = false;
    }
  }

  // ----- Live conversations (experimental, feature-flagged) -----
  async function startLive() {
    if (!liveAvailable || !state.personalityId) return;
    els.chatEmpty.hidden = true;
    els.chat.hidden = false;
    els.form.hidden = true;
    els.livePanel.hidden = false;
    els.chatTitle.textContent = 'Live-samtal';
    els.messages.innerHTML = '';
    root.classList.add('fa-chat-open');
    els.liveStatus.textContent = 'Klicka på Anslut för att starta.';
  }

  els.liveConnect?.addEventListener('click', async () => {
    try {
      els.liveStatus.textContent = 'Begär mikrofonåtkomst…';
      await navigator.mediaDevices.getUserMedia({ audio: true });
      els.liveStatus.textContent = 'Hämtar sessionsuppgifter…';
      const session = await api.request('/live/session', {
        method: 'POST',
        body: JSON.stringify({ personalityId: state.personalityId }),
      });
      els.liveStatus.textContent = 'Ansluter…';
      const { Conversation } = await import('https://cdn.jsdelivr.net/npm/@elevenlabs/client/+esm');
      state.liveSession = await Conversation.startSession({
        signedUrl: session.signedUrl,
        onConnect: () => {
          els.liveStatus.textContent = 'Ansluten – prata på!';
          els.liveConnect.hidden = true;
          els.liveMute.hidden = false;
          els.liveEnd.hidden = false;
          document.getElementById('fa-live-visual')?.classList.add('is-active');
        },
        onDisconnect: () => stopLive(),
        onError: () => {
          els.liveStatus.textContent = 'Anslutningen misslyckades.';
          stopLive();
        },
      });
    } catch (e) {
      els.liveStatus.textContent = e.name === 'NotAllowedError'
        ? 'Mikrofonåtkomst nekades. Tillåt mikrofonen i webbläsaren och försök igen.'
        : (e.message || 'Live-samtalet kunde inte startas.');
    }
  });

  els.liveMute?.addEventListener('click', () => {
    if (!state.liveSession) return;
    const muted = els.liveMute.dataset.muted === 'true';
    try { state.liveSession.setMicMuted?.(!muted); } catch { /* best effort */ }
    els.liveMute.dataset.muted = String(!muted);
    els.liveMute.textContent = muted ? 'Tysta mikrofon' : 'Slå på mikrofon';
  });

  els.liveEnd?.addEventListener('click', () => stopLive());

  function stopLive() {
    if (state.liveSession) {
      try { state.liveSession.endSession?.(); } catch { /* best effort */ }
      state.liveSession = null;
    }
    els.liveConnect.hidden = false;
    els.liveMute.hidden = true;
    els.liveEnd.hidden = true;
    document.getElementById('fa-live-visual')?.classList.remove('is-active');
    if (els.liveStatus) els.liveStatus.textContent = 'Redo att ansluta';
  }

  // Initial load
  loadConversations();
}
