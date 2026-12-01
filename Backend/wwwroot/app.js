const STORAGE_TOKEN = 'academiagym_token';
const STORAGE_USER = 'academiagym_user';
const METODOS = ['Pix', 'Boleto', 'Cartão'];

const state = {
  section: 'dashboard',
  alunos: [],
  planos: [],
  pagamentos: []
};

const formatBRL = (value) =>
  Number(value || 0).toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' });

const formatDate = (iso) => {
  if (!iso) return '—';
  const d = new Date(iso);
  return Number.isNaN(d.getTime()) ? '—' : d.toLocaleDateString('pt-BR');
};

const escapeHtml = (str) =>
  String(str ?? '').replace(/[&<>"']/g, (ch) => ({
    '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
  }[ch]));

function showToast(message, type = 'success') {
  const container = document.getElementById('toast-container');
  const el = document.createElement('div');
  el.className = `toast toast-${type}`;
  el.textContent = message;
  container.appendChild(el);
  setTimeout(() => el.remove(), 3500);
}

function getToken() {
  return localStorage.getItem(STORAGE_TOKEN);
}

function saveSession(authResponse) {
  localStorage.setItem(STORAGE_TOKEN, authResponse.token);
  localStorage.setItem(STORAGE_USER, JSON.stringify({
    nome: authResponse.nome,
    email: authResponse.email
  }));
}

function clearSession() {
  localStorage.removeItem(STORAGE_TOKEN);
  localStorage.removeItem(STORAGE_USER);
}

async function apiFetch(path, options = {}) {
  const token = getToken();
  const headers = { 'Content-Type': 'application/json', ...(options.headers || {}) };
  if (token) headers.Authorization = `Bearer ${token}`;

  const response = await fetch(path, { ...options, headers });

  if (response.status === 401 && !path.startsWith('/api/auth/')) {
    clearSession();
    showAuthView();
    showToast('Sessão expirada. Faça login novamente.', 'error');
    throw new Error('Unauthorized');
  }

  if (response.status === 204) return null;

  const text = await response.text();
  const data = text ? JSON.parse(text) : null;

  if (!response.ok) {
    const msg = data?.message || data?.title || `Erro ${response.status}`;
    throw new Error(msg);
  }

  return data;
}

// ───────── Autenticação ─────────

function switchAuthMode(mode) {
  const isLogin = mode === 'login';
  document.getElementById('login-form').classList.toggle('hidden', !isLogin);
  document.getElementById('register-form').classList.toggle('hidden', isLogin);
  document.getElementById('tab-btn-login').classList.toggle('active', isLogin);
  document.getElementById('tab-btn-register').classList.toggle('active', !isLogin);
}

async function handleLogin(event) {
  event.preventDefault();
  const fd = new FormData(event.target);
  try {
    const data = await apiFetch('/api/auth/login', {
      method: 'POST',
      body: JSON.stringify({
        email: fd.get('email'),
        senha: fd.get('senha')
      })
    });
    saveSession(data);
    showToast(`Bem-vindo, ${data.nome}!`);
    await showAppView();
  } catch (err) {
    showToast('E-mail ou senha inválidos.', 'error');
  }
}

async function handleRegister(event) {
  event.preventDefault();
  const fd = new FormData(event.target);
  const payload = {
    nome: fd.get('nome'),
    email: fd.get('email'),
    senha: fd.get('senha')
  };

  try {
    await apiFetch('/api/auth/register', {
      method: 'POST',
      body: JSON.stringify(payload)
    });
    const loginData = await apiFetch('/api/auth/login', {
      method: 'POST',
      body: JSON.stringify({ email: payload.email, senha: payload.senha })
    });
    saveSession(loginData);
    showToast('Conta criada com sucesso!');
    await showAppView();
  } catch (err) {
    showToast(err.message, 'error');
  }
}

function logout() {
  clearSession();
  showAuthView();
}

function showAuthView() {
  document.getElementById('app-view').classList.add('hidden');
  document.getElementById('auth-view').classList.remove('hidden');
}

async function showAppView() {
  const user = JSON.parse(localStorage.getItem(STORAGE_USER) || '{}');
  document.getElementById('user-name').textContent = user.nome || 'Administrador';
  document.getElementById('user-email').textContent = user.email || '';
  document.getElementById('auth-view').classList.add('hidden');
  document.getElementById('app-view').classList.remove('hidden');
  await loadAllData();
  navigate(state.section);
}

// ───────── Navegação e Dados ─────────

function navigate(section) {
  state.section = section;
  document.querySelectorAll('.page-section').forEach((el) => el.classList.add('hidden'));
  document.getElementById(`section-${section}`).classList.remove('hidden');
  document.querySelectorAll('.nav-item').forEach((btn) => {
    btn.classList.toggle('active', btn.dataset.section === section);
  });
  renderAll();
}

async function loadAllData() {
  const [planos, alunos, pagamentos] = await Promise.all([
    apiFetch('/api/planos'),
    apiFetch('/api/alunos'),
    apiFetch('/api/pagamentos')
  ]);
  state.planos = planos || [];
  state.alunos = alunos || [];
  state.pagamentos = pagamentos || [];
}

function renderAll() {
  renderDashboard();
  renderAlunos();
  renderPlanos();
  renderPagamentos();
}

function renderDashboard() {
  document.getElementById('kpi-alunos').textContent = state.alunos.length;
  document.getElementById('kpi-planos').textContent = state.planos.length;
  document.getElementById('kpi-pagamentos').textContent = state.pagamentos.length;
  const receita = state.pagamentos.reduce((sum, p) => sum + Number(p.valor || 0), 0);
  document.getElementById('kpi-receita').textContent = formatBRL(receita);

  const recentEl = document.getElementById('dashboard-recent-payments');
  const recent = [...state.pagamentos].slice(-5).reverse();
  recentEl.innerHTML = recent.length
    ? recent.map((p) => `
      <div class="list-row">
        <div>
          <strong>${escapeHtml(p.alunoNome)}</strong>
          <div class="text-muted">${escapeHtml(p.planoNome)} • ${METODOS[p.metodo] ?? 'Outro'}</div>
        </div>
        <div class="text-right">
          <div class="text-success">${formatBRL(p.valor)}</div>
          <div class="text-muted">${formatDate(p.dataPagamento)}</div>
        </div>
      </div>`).join('')
    : '<div class="empty-state">Nenhum pagamento registrado ainda.</div>';

  const distEl = document.getElementById('dashboard-plan-distribution');
  const total = Math.max(state.alunos.length, 1);
  distEl.innerHTML = state.planos.length
    ? state.planos.map((pl) => {
        const pct = Math.round(((pl.totalAlunos || 0) / total) * 100);
        return `
          <div class="progress-item">
            <div class="progress-meta">
              <span><strong>${escapeHtml(pl.nome)}</strong></span>
              <span class="text-muted">${pl.totalAlunos} aluno(s) (${pct}%)</span>
            </div>
            <div class="progress-track">
              <div class="progress-fill" style="width: ${pct}%"></div>
            </div>
          </div>`;
      }).join('')
    : '<div class="empty-state">Cadastre um plano para acompanhar a distribuição.</div>';
}

function renderAlunos() {
  const q = (document.getElementById('search-alunos')?.value || '').toLowerCase();
  const filtered = state.alunos.filter((a) =>
    a.nome.toLowerCase().includes(q) ||
    a.email.toLowerCase().includes(q) ||
    (a.planoNome || '').toLowerCase().includes(q)
  );

  const tbody = document.getElementById('alunos-tbody');
  tbody.innerHTML = filtered.length
    ? filtered.map((a) => `
      <tr>
        <td><strong>${escapeHtml(a.nome)}</strong></td>
        <td class="text-muted">${escapeHtml(a.email)}</td>
        <td class="text-muted">${escapeHtml(a.telefone || '—')}</td>
        <td class="text-muted">${formatDate(a.dataNascimento)}</td>
        <td><span class="badge badge-sky">${escapeHtml(a.planoNome || '—')}</span></td>
        <td class="text-right">
          <button type="button" class="link-btn" onclick="openAlunoModal('${a.id}')">Editar</button>
          &nbsp;·&nbsp;
          <button type="button" class="link-btn link-danger" onclick="deleteAluno('${a.id}')">Excluir</button>
        </td>
      </tr>`).join('')
    : '<tr><td colspan="6" class="empty-state">Nenhum aluno encontrado.</td></tr>';
}

function renderPlanos() {
  const grid = document.getElementById('planos-grid');
  grid.innerHTML = state.planos.length
    ? state.planos.map((p) => `
      <article class="plano-card">
        <div>
          <div class="card-header">
            <h3>${escapeHtml(p.nome)}</h3>
            <span class="badge">${p.totalAlunos} aluno(s)</span>
          </div>
          <div class="plano-price">${formatBRL(p.valorMensal)} <span>/mês</span></div>
          <p class="plano-desc">${escapeHtml(p.descricao || 'Sem descrição.')}</p>
        </div>
        <div class="plano-actions">
          <button type="button" class="link-btn" onclick="openPlanoModal('${p.id}')">Editar</button>
          <button type="button" class="link-btn link-danger" onclick="deletePlano('${p.id}')">Excluir</button>
        </div>
      </article>`).join('')
    : '<div class="card empty-state">Nenhum plano cadastrado. Clique em "+ Novo Plano" para começar.</div>';
}

function renderPagamentos() {
  const q = (document.getElementById('search-pagamentos')?.value || '').toLowerCase();
  const filtered = state.pagamentos.filter((p) =>
    (p.alunoNome || '').toLowerCase().includes(q) ||
    (p.planoNome || '').toLowerCase().includes(q) ||
    (p.transactionId || '').toLowerCase().includes(q)
  );

  const tbody = document.getElementById('pagamentos-tbody');
  tbody.innerHTML = filtered.length
    ? filtered.map((p) => `
      <tr>
        <td><strong>${escapeHtml(p.alunoNome)}</strong></td>
        <td class="text-muted">${escapeHtml(p.planoNome)}</td>
        <td><span class="badge">${METODOS[p.metodo] ?? 'Outro'}</span></td>
        <td class="text-success">${formatBRL(p.valor)}</td>
        <td class="text-muted">${formatDate(p.dataPagamento)}</td>
        <td class="mono text-muted">${escapeHtml(p.transactionId || '—')}</td>
        <td class="text-right">
          <button type="button" class="link-btn link-danger" onclick="deletePagamento('${p.id}')">Excluir</button>
        </td>
      </tr>`).join('')
    : '<tr><td colspan="7" class="empty-state">Nenhum pagamento encontrado.</td></tr>';
}

// ───────── Modais & CRUD ─────────

function openModal(title, formHtml, onSubmit) {
  document.getElementById('modal-title').textContent = title;
  const form = document.getElementById('modal-form');
  form.innerHTML = formHtml;
  form.onsubmit = onSubmit;
  document.getElementById('modal-backdrop').classList.remove('hidden');
}

function closeModal() {
  document.getElementById('modal-backdrop').classList.add('hidden');
}

function openPlanoModal(id = null) {
  const plano = id ? state.planos.find((p) => p.id === id) : null;
  openModal(
    plano ? 'Editar Plano' : 'Novo Plano',
    `
      <div class="field">
        <label>Nome do plano</label>
        <input name="nome" required maxlength="100" value="${escapeHtml(plano?.nome || '')}" placeholder="Ex: Plano Mensal" />
      </div>
      <div class="field">
        <label>Valor mensal (R$)</label>
        <input name="valorMensal" type="number" step="0.01" min="0" required value="${plano?.valorMensal ?? ''}" placeholder="89.90" />
      </div>
      <div class="field">
        <label>Descrição</label>
        <input name="descricao" value="${escapeHtml(plano?.descricao || '')}" placeholder="O que está incluso no plano" />
      </div>
      <div class="modal-footer">
        <button type="button" class="btn btn-secondary" onclick="closeModal()">Cancelar</button>
        <button type="submit" class="btn btn-primary">${plano ? 'Salvar alterações' : 'Criar plano'}</button>
      </div>
    `,
    async (e) => {
      e.preventDefault();
      const fd = new FormData(e.target);
      const body = JSON.stringify({
        nome: fd.get('nome'),
        valorMensal: parseFloat(fd.get('valorMensal')),
        descricao: fd.get('descricao') || null
      });
      try {
        await apiFetch(plano ? `/api/planos/${plano.id}` : '/api/planos', {
          method: plano ? 'PUT' : 'POST',
          body
        });
        closeModal();
        await loadAllData();
        renderAll();
        showToast(plano ? 'Plano atualizado!' : 'Plano criado!');
      } catch (err) {
        showToast(err.message, 'error');
      }
    }
  );
}

function openAlunoModal(id = null) {
  if (!state.planos.length) {
    showToast('Cadastre ao menos um plano antes de adicionar alunos.', 'error');
    navigate('planos');
    return;
  }

  const aluno = id ? state.alunos.find((a) => a.id === id) : null;
  const dateVal = aluno?.dataNascimento ? String(aluno.dataNascimento).slice(0, 10) : '1995-01-01';
  const planOptions = state.planos.map((p) =>
    `<option value="${p.id}" ${aluno?.planoId === p.id ? 'selected' : ''}>${escapeHtml(p.nome)} (${formatBRL(p.valorMensal)})</option>`
  ).join('');

  openModal(
    aluno ? 'Editar Aluno' : 'Novo Aluno',
    `
      <div class="field">
        <label>Nome completo</label>
        <input name="nome" required maxlength="100" value="${escapeHtml(aluno?.nome || '')}" placeholder="Ex: João Silva" />
      </div>
      <div class="field">
        <label>E-mail</label>
        <input name="email" type="email" required value="${escapeHtml(aluno?.email || '')}" placeholder="joao@email.com" />
      </div>
      <div class="form-row">
        <div class="field">
          <label>Telefone</label>
          <input name="telefone" value="${escapeHtml(aluno?.telefone || '')}" placeholder="(11) 99999-0000" />
        </div>
        <div class="field">
          <label>Data de nascimento</label>
          <input name="dataNascimento" type="date" required value="${dateVal}" />
        </div>
      </div>
      <div class="field">
        <label>Plano</label>
        <select name="planoId" required>${planOptions}</select>
      </div>
      <div class="modal-footer">
        <button type="button" class="btn btn-secondary" onclick="closeModal()">Cancelar</button>
        <button type="submit" class="btn btn-primary">${aluno ? 'Salvar alterações' : 'Cadastrar aluno'}</button>
      </div>
    `,
    async (e) => {
      e.preventDefault();
      const fd = new FormData(e.target);
      const body = JSON.stringify({
        nome: fd.get('nome'),
        email: fd.get('email'),
        telefone: fd.get('telefone') || null,
        dataNascimento: fd.get('dataNascimento'),
        planoId: fd.get('planoId')
      });
      try {
        await apiFetch(aluno ? `/api/alunos/${aluno.id}` : '/api/alunos', {
          method: aluno ? 'PUT' : 'POST',
          body
        });
        closeModal();
        await loadAllData();
        renderAll();
        showToast(aluno ? 'Aluno atualizado!' : 'Aluno cadastrado!');
      } catch (err) {
        showToast(err.message, 'error');
      }
    }
  );
}

function openPagamentoModal() {
  if (!state.alunos.length || !state.planos.length) {
    showToast('É necessário ter ao menos um aluno e um plano cadastrados.', 'error');
    return;
  }

  const alunoOptions = state.alunos.map((a) =>
    `<option value="${a.id}" data-plano="${a.planoId}">${escapeHtml(a.nome)}</option>`
  ).join('');
  const planoOptions = state.planos.map((p) =>
    `<option value="${p.id}" data-valor="${p.valorMensal}">${escapeHtml(p.nome)} (${formatBRL(p.valorMensal)})</option>`
  ).join('');

  const primeiroPlano = state.planos[0];

  openModal(
    'Registrar Pagamento',
    `
      <div class="field">
        <label>Aluno</label>
        <select id="pag-aluno" name="alunoId" required>${alunoOptions}</select>
      </div>
      <div class="field">
        <label>Plano</label>
        <select id="pag-plano" name="planoId" required>${planoOptions}</select>
      </div>
      <div class="form-row">
        <div class="field">
          <label>Método</label>
          <select name="metodo">
            <option value="0">Pix</option>
            <option value="1">Boleto</option>
            <option value="2">Cartão</option>
          </select>
        </div>
        <div class="field">
          <label>Valor (R$)</label>
          <input id="pag-valor" name="valor" type="number" step="0.01" min="0" required value="${primeiroPlano?.valorMensal ?? ''}" />
        </div>
      </div>
      <div class="field">
        <label>ID da Transação (opcional)</label>
        <input name="transactionId" placeholder="Ex: PIX-123456" />
      </div>
      <div class="modal-footer">
        <button type="button" class="btn btn-secondary" onclick="closeModal()">Cancelar</button>
        <button type="submit" class="btn btn-primary">Confirmar pagamento</button>
      </div>
    `,
    async (e) => {
      e.preventDefault();
      const fd = new FormData(e.target);
      try {
        await apiFetch('/api/pagamentos', {
          method: 'POST',
          body: JSON.stringify({
            alunoId: fd.get('alunoId'),
            planoId: fd.get('planoId'),
            metodo: parseInt(fd.get('metodo'), 10),
            valor: parseFloat(fd.get('valor')),
            transactionId: fd.get('transactionId') || null
          })
        });
        closeModal();
        await loadAllData();
        renderAll();
        showToast('Pagamento registrado!');
      } catch (err) {
        showToast(err.message, 'error');
      }
    }
  );

  // Sincroniza plano e valor ao selecionar aluno ou plano
  const alunoSel = document.getElementById('pag-aluno');
  const planoSel = document.getElementById('pag-plano');
  const valorInput = document.getElementById('pag-valor');

  const syncValor = () => {
    const opt = planoSel.selectedOptions[0];
    if (opt?.dataset.valor) valorInput.value = opt.dataset.valor;
  };

  alunoSel.addEventListener('change', () => {
    const planoId = alunoSel.selectedOptions[0]?.dataset.plano;
    if (planoId) {
      planoSel.value = planoId;
      syncValor();
    }
  });
  planoSel.addEventListener('change', syncValor);
  alunoSel.dispatchEvent(new Event('change'));
}

async function deletePlano(id) {
  if (!confirm('Deseja realmente excluir este plano?')) return;
  try {
    await apiFetch(`/api/planos/${id}`, { method: 'DELETE' });
    await loadAllData();
    renderAll();
    showToast('Plano excluído.');
  } catch (err) {
    showToast(err.message, 'error');
  }
}

async function deleteAluno(id) {
  if (!confirm('Deseja realmente excluir este aluno?')) return;
  try {
    await apiFetch(`/api/alunos/${id}`, { method: 'DELETE' });
    await loadAllData();
    renderAll();
    showToast('Aluno excluído.');
  } catch (err) {
    showToast(err.message, 'error');
  }
}

async function deletePagamento(id) {
  if (!confirm('Deseja realmente excluir este pagamento?')) return;
  try {
    await apiFetch(`/api/pagamentos/${id}`, { method: 'DELETE' });
    await loadAllData();
    renderAll();
    showToast('Pagamento excluído.');
  } catch (err) {
    showToast(err.message, 'error');
  }
}

// Inicialização
(async function init() {
  if (getToken()) {
    try {
      await showAppView();
      return;
    } catch {
      clearSession();
    }
  }
  showAuthView();
})();
