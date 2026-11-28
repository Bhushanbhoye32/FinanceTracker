const state = {
  token: localStorage.getItem('ft_token') || '',
  user: null,
  categories: [],
  transactions: [],
  calc: {
    monthlySalary: 50000,
    monthYear: new Date().toISOString().slice(0, 7),
    splitDays: 1,
    bills: []
  }
};

const currentMonth = new Date().toISOString().slice(0, 7);

// --- Helpers ---
function showToast(msg, isError = false) {
  const el = document.getElementById('toast');
  el.textContent = msg;
  el.style.borderColor = isError ? 'var(--red)' : 'var(--green)';
  el.classList.remove('hidden');
  setTimeout(() => el.classList.add('hidden'), 3200);
}

function formatMoney(amount) {
  const currency = state.user?.currency || 'USD';
  try {
    return new Intl.NumberFormat(undefined, { style: 'currency', currency }).format(amount);
  } catch {
    return `${currency} ${Number(amount).toFixed(2)}`;
  }
}

async function api(path, options = {}) {
  const headers = { 'Content-Type': 'application/json', ...(options.headers || {}) };
  if (state.token) {
    headers['Authorization'] = `Bearer ${state.token}`;
  }

  const res = await fetch(path, { ...options, headers });
  if (res.status === 401) {
    logout();
    throw new Error('Session expired. Please sign in again.');
  }

  if (res.status === 204) return null;

  const data = await res.json().catch(() => ({}));
  if (!res.ok) {
    throw new Error(data.message || data.title || 'Request failed');
  }
  return data;
}

// --- Auth ---
function setSession(auth) {
  state.token = auth.token;
  state.user = auth.user;
  localStorage.setItem('ft_token', auth.token);
  enterApp();
}

function logout() {
  state.token = '';
  state.user = null;
  localStorage.removeItem('ft_token');
  document.getElementById('app-view').classList.add('hidden');
  document.getElementById('auth-view').classList.remove('hidden');
}

async function enterApp() {
  try {
    if (!state.user) {
      state.user = await api('/api/auth/me');
    }
    document.getElementById('auth-view').classList.add('hidden');
    document.getElementById('app-view').classList.remove('hidden');

    document.getElementById('user-name-label').textContent = state.user.fullName;
    document.getElementById('user-role-label').textContent = `${state.user.role} · ${state.user.currency}`;

    const adminNav = document.getElementById('nav-admin');
    adminNav.classList.toggle('hidden', state.user.role !== 'Admin');

    document.getElementById('dash-month').value = currentMonth;
    document.getElementById('budget-month').value = currentMonth;

    await loadCategories();
    await loadDashboard();
  } catch (err) {
    showToast(err.message, true);
  }
}

// --- Navigation ---
function switchPage(page) {
  document.querySelectorAll('.nav-item').forEach(btn => {
    btn.classList.toggle('active', btn.dataset.page === page);
  });
  document.querySelectorAll('.page').forEach(sec => {
    sec.classList.toggle('hidden', sec.id !== `page-${page}`);
  });

  if (page === 'dashboard') loadDashboard();
  if (page === 'transactions') loadTransactions();
  if (page === 'calculator') loadCalculator();
  if (page === 'budgets') loadBudgets();
  if (page === 'categories') renderCategories();
  if (page === 'profile') loadProfile();
  if (page === 'admin') loadAdminUsers();
}

// --- Data Loaders ---
async function loadCategories() {
  state.categories = await api('/api/categories');
  populateCategorySelects();
}

function populateCategorySelects() {
  const filterSel = document.getElementById('tx-filter-category');
  const budgetSel = document.getElementById('budget-category');
  const txType = document.getElementById('tx-type').value;
  const txCatSel = document.getElementById('tx-category');

  const currentFilter = filterSel.value;
  filterSel.innerHTML = '<option value="">All Categories</option>' +
    state.categories.map(c => `<option value="${c.name}">${c.name} (${c.type})</option>`).join('');
  filterSel.value = currentFilter;

  const expenseCats = state.categories.filter(c => c.type === 'Expense');
  budgetSel.innerHTML = expenseCats.map(c => `<option value="${c.name}">${c.name}</option>`).join('');

  const matching = state.categories.filter(c => c.type === txType);
  txCatSel.innerHTML = matching.map(c => `<option value="${c.name}">${c.name}</option>`).join('');
}

async function loadDashboard() {
  const month = document.getElementById('dash-month').value;
  const query = month ? `?month=${encodeURIComponent(month)}` : '';
  const [summary, txs] = await Promise.all([
    api(`/api/transactions/summary${query}`),
    api(`/api/transactions${query}`)
  ]);

  document.getElementById('kpi-income').textContent = formatMoney(summary.totalIncome);
  document.getElementById('kpi-expenses').textContent = formatMoney(summary.totalExpenses);
  const balEl = document.getElementById('kpi-balance');
  balEl.textContent = formatMoney(summary.balance);
  balEl.className = `kpi-value ${summary.balance >= 0 ? 'text-green' : 'text-red'}`;
  document.getElementById('kpi-savings').textContent = `${summary.savingsRate}%`;

  const breakdownEl = document.getElementById('category-breakdown');
  const entries = Object.entries(summary.expensesByCategory || {}).sort((a, b) => b[1] - a[1]);
  if (entries.length === 0) {
    breakdownEl.innerHTML = '<p class="muted">No expenses for this period.</p>';
  } else {
    const totalExp = summary.totalExpenses || 1;
    breakdownEl.innerHTML = entries.map(([cat, amt]) => {
      const pct = Math.min(100, Math.round((amt / totalExp) * 100));
      return `
        <div class="breakdown-row">
          <div class="breakdown-meta"><span>${cat}</span><span>${formatMoney(amt)} (${pct}%)</span></div>
          <div class="progress-track"><div class="progress-fill" style="width:${pct}%"></div></div>
        </div>`;
    }).join('');
  }

  const recentEl = document.getElementById('recent-transactions');
  const top5 = txs.slice(0, 5);
  recentEl.innerHTML = top5.length === 0
    ? '<p class="muted">No transactions yet.</p>'
    : top5.map(t => `
        <div class="recent-item">
          <div>
            <div><strong>${t.title}</strong></div>
            <div class="muted">${t.category} · ${t.date.slice(0, 10)}</div>
          </div>
          <strong class="${t.type === 'Income' ? 'text-green' : 'text-red'}">
            ${t.type === 'Income' ? '+' : '-'}${formatMoney(t.amount)}
          </strong>
        </div>`).join('');
}

async function loadTransactions() {
  const params = new URLSearchParams();
  const search = document.getElementById('tx-search').value.trim();
  const type = document.getElementById('tx-filter-type').value;
  const category = document.getElementById('tx-filter-category').value;
  const month = document.getElementById('tx-filter-month').value;

  if (search) params.set('search', search);
  if (type) params.set('type', type);
  if (category) params.set('category', category);
  if (month) params.set('month', month);

  state.transactions = await api(`/api/transactions?${params.toString()}`);
  const tbody = document.getElementById('tx-table-body');
  if (state.transactions.length === 0) {
    tbody.innerHTML = '<tr><td colspan="6" class="muted">No matching transactions.</td></tr>';
    return;
  }

  tbody.innerHTML = state.transactions.map(t => `
    <tr>
      <td>${t.date.slice(0, 10)}</td>
      <td>
        <div><strong>${t.title}</strong></div>
        ${t.notes ? `<div class="muted">${t.notes}</div>` : ''}
      </td>
      <td>${t.category}</td>
      <td><span class="badge ${t.type === 'Income' ? 'badge-income' : 'badge-expense'}">${t.type}</span></td>
      <td class="right ${t.type === 'Income' ? 'text-green' : 'text-red'}">
        <strong>${t.type === 'Income' ? '+' : '-'}${formatMoney(t.amount)}</strong>
      </td>
      <td class="right">
        <button class="btn btn-outline btn-sm" onclick="editTx('${t.id}')">Edit</button>
        <button class="btn btn-danger btn-sm" onclick="deleteTx('${t.id}')">Delete</button>
      </td>
    </tr>`).join('');
}

async function loadBudgets() {
  const month = document.getElementById('budget-month').value || currentMonth;
  const budgets = await api(`/api/budgets?month=${encodeURIComponent(month)}`);
  const grid = document.getElementById('budgets-grid');

  if (budgets.length === 0) {
    grid.innerHTML = '<div class="card"><p class="muted">No budgets set for this month yet.</p></div>';
    return;
  }

  grid.innerHTML = budgets.map(b => {
    const pct = Math.min(100, b.percentUsed);
    const barClass = b.percentUsed >= 100 ? 'red' : b.percentUsed >= 75 ? 'amber' : 'green';
    return `
      <div class="budget-card">
        <div class="breakdown-meta">
          <strong>${b.category}</strong>
          <button class="btn btn-danger btn-sm" onclick="deleteBudget('${b.id}')">Remove</button>
        </div>
        <div class="breakdown-meta muted">
          <span>Spent: ${formatMoney(b.spent)}</span>
          <span>Limit: ${formatMoney(b.monthlyLimit)}</span>
        </div>
        <div class="progress-track"><div class="progress-fill ${barClass}" style="width:${pct}%"></div></div>
        <div class="muted">${b.percentUsed}% used · ${b.remaining >= 0 ? `${formatMoney(b.remaining)} left` : `${formatMoney(Math.abs(b.remaining))} over`}</div>
      </div>`;
  }).join('');
}

function renderCategories() {
  const grid = document.getElementById('categories-grid');
  grid.innerHTML = state.categories.map(c => `
    <div class="cat-card">
      <div>
        <div><span class="cat-dot" style="background:${c.color}"></span><strong>${c.name}</strong></div>
        <div class="muted">${c.type} · ${c.isSystem ? 'System' : 'Custom'}</div>
      </div>
      ${c.isSystem
        ? '<span class="badge badge-neutral">Default</span>'
        : `<button class="btn btn-danger btn-sm" onclick="deleteCategory('${c.id}')">Delete</button>`}
    </div>`).join('');
}

function loadProfile() {
  document.getElementById('prof-name').value = state.user.fullName;
  document.getElementById('prof-email').value = state.user.email;
  document.getElementById('prof-role').value = state.user.role;
  document.getElementById('prof-currency').value = state.user.currency;
}

async function loadAdminUsers() {
  const users = await api('/api/admin/users');
  document.getElementById('admin-users-body').innerHTML = users.map(u => `
    <tr>
      <td>${u.fullName}</td>
      <td>${u.email}</td>
      <td><span class="badge badge-neutral">${u.role}</span></td>
      <td>${u.currency}</td>
      <td class="right">${u.transactionCount}</td>
    </tr>`).join('');
}

// --- Custom Calculator ---
function getDaysInMonth(monthYear) {
  const [y, m] = (monthYear || currentMonth).split('-').map(Number);
  if (!y || !m) return 30;
  return new Date(y, m, 0).getDate();
}

async function loadCalculator() {
  try {
    const plan = await api('/api/calculator');
    state.calc = {
      monthlySalary: Number(plan.monthlySalary) || 0,
      monthYear: plan.monthYear || currentMonth,
      splitDays: Number(plan.splitDays) || 1,
      bills: Array.isArray(plan.bills) ? plan.bills.map(b => ({ name: b.name, amount: Number(b.amount) || 0 })) : []
    };
  } catch (err) {
    showToast(err.message, true);
  }

  document.getElementById('calc-salary').value = state.calc.monthlySalary;
  document.getElementById('calc-month').value = state.calc.monthYear;
  document.getElementById('calc-custom-days').value = state.calc.splitDays;
  syncSplitPills();
  renderCalcBills();
  updateCalcResults();
}

function syncSplitPills() {
  const d = Number(state.calc.splitDays) || 1;
  document.querySelectorAll('.split-pill').forEach(btn => {
    btn.classList.toggle('active', Number(btn.dataset.days) === d);
  });
}

function renderCalcBills() {
  const container = document.getElementById('calc-bills-list');
  if (state.calc.bills.length === 0) {
    container.innerHTML = '<p class="muted">No fixed bills added yet. Use quick-add or add a custom expense below.</p>';
    return;
  }

  container.innerHTML = state.calc.bills.map((bill, idx) => `
    <div class="calc-bill-row">
      <input type="text" value="${bill.name.replace(/"/g, '&quot;')}" placeholder="Expense name"
        oninput="updateCalcBill(${idx}, 'name', this.value)" />
      <input type="number" min="0" step="0.01" value="${bill.amount}" placeholder="0.00"
        oninput="updateCalcBill(${idx}, 'amount', this.value)" />
      <button type="button" class="btn btn-danger btn-sm" onclick="removeCalcBill(${idx})">Remove</button>
    </div>`).join('');
}

window.updateCalcBill = (idx, field, value) => {
  if (!state.calc.bills[idx]) return;
  state.calc.bills[idx][field] = field === 'amount' ? (parseFloat(value) || 0) : value;
  updateCalcResults();
};

window.removeCalcBill = (idx) => {
  state.calc.bills.splice(idx, 1);
  renderCalcBills();
  updateCalcResults();
};

function updateCalcResults() {
  const salary = Number(state.calc.monthlySalary) || 0;
  const totalBills = state.calc.bills.reduce((sum, b) => sum + (Number(b.amount) || 0), 0);
  const remaining = salary - totalBills;
  const daysInMonth = getDaysInMonth(state.calc.monthYear);
  const weeksInMonth = Math.floor(daysInMonth / 7) || 4;
  const splitDays = Math.max(1, Math.min(31, Number(state.calc.splitDays) || 1));

  document.getElementById('calc-days-badge').textContent = `${daysInMonth} Days`;
  document.getElementById('calc-total-bills').textContent = formatMoney(totalBills);

  const remEl = document.getElementById('calc-remaining');
  remEl.textContent = formatMoney(remaining);
  remEl.className = `calc-stat ${remaining >= 0 ? 'text-green' : 'text-red'}`;

  const pct = salary > 0 ? Math.min(100, Math.round((totalBills / salary) * 100)) : 0;
  const fill = document.getElementById('calc-alloc-fill');
  fill.style.width = `${pct}%`;
  fill.className = `progress-fill ${pct >= 90 ? 'red' : pct >= 70 ? 'amber' : ''}`;
  document.getElementById('calc-alloc-caption').textContent = `${pct}% of salary committed to fixed bills`;

  let periods;
  let label;
  let formula;
  if (splitDays === 7) {
    periods = weeksInMonth;
    label = 'Weekly Expense Allowance';
    formula = `${formatMoney(remaining)} ÷ ${periods} weeks (in ${daysInMonth}-day month)`;
  } else {
    periods = daysInMonth / splitDays;
    label = splitDays === 1 ? 'Daily Expense Allowance' : `Every ${splitDays} Days Allowance`;
    const periodLabel = splitDays === 1 ? `${daysInMonth} days` : `${Number(periods.toFixed(2))} periods (${daysInMonth} ÷ ${splitDays})`;
    formula = `${formatMoney(remaining)} ÷ ${periodLabel}`;
  }

  const heroAllowance = periods > 0 ? remaining / periods : 0;
  document.getElementById('calc-hero-label').textContent = label;
  document.getElementById('calc-hero-value').textContent = formatMoney(heroAllowance);
  document.getElementById('calc-hero-formula').textContent = formula;

  document.getElementById('calc-cmp-daily').textContent = formatMoney(remaining / daysInMonth);
  document.getElementById('calc-cmp-daily-sub').textContent = `÷ ${daysInMonth} days`;

  const twoDayPeriods = daysInMonth / 2;
  document.getElementById('calc-cmp-2day').textContent = formatMoney(remaining / twoDayPeriods);
  document.getElementById('calc-cmp-2day-sub').textContent = `÷ ${twoDayPeriods} periods`;

  document.getElementById('calc-cmp-weekly').textContent = formatMoney(remaining / weeksInMonth);
  document.getElementById('calc-cmp-weekly-sub').textContent = `÷ ${weeksInMonth} weeks`;
}

// --- Modal & Actions ---
function openTxModal(tx = null) {
  document.getElementById('tx-id').value = tx ? tx.id : '';
  document.getElementById('tx-modal-title').textContent = tx ? 'Edit Transaction' : 'Add Transaction';
  document.getElementById('tx-title').value = tx ? tx.title : '';
  document.getElementById('tx-type').value = tx ? tx.type : 'Expense';
  populateCategorySelects();
  if (tx) document.getElementById('tx-category').value = tx.category;
  document.getElementById('tx-amount').value = tx ? tx.amount : '';
  document.getElementById('tx-date').value = tx ? tx.date.slice(0, 10) : new Date().toISOString().slice(0, 10);
  document.getElementById('tx-notes').value = tx?.notes || '';
  document.getElementById('tx-modal').classList.remove('hidden');
}

function closeTxModal() {
  document.getElementById('tx-modal').classList.add('hidden');
}

window.editTx = (id) => {
  const tx = state.transactions.find(t => t.id === id);
  if (tx) openTxModal(tx);
};

window.deleteTx = async (id) => {
  await api(`/api/transactions/${id}`, { method: 'DELETE' });
  showToast('Transaction deleted');
  await loadTransactions();
};

window.deleteBudget = async (id) => {
  await api(`/api/budgets/${id}`, { method: 'DELETE' });
  showToast('Budget removed');
  await loadBudgets();
};

window.deleteCategory = async (id) => {
  await api(`/api/categories/${id}`, { method: 'DELETE' });
  showToast('Category deleted');
  await loadCategories();
  renderCategories();
};

// --- Event Wiring ---
document.getElementById('tab-login').addEventListener('click', () => {
  document.getElementById('tab-login').classList.add('active');
  document.getElementById('tab-register').classList.remove('active');
  document.getElementById('login-form').classList.remove('hidden');
  document.getElementById('register-form').classList.add('hidden');
});

document.getElementById('tab-register').addEventListener('click', () => {
  document.getElementById('tab-register').classList.add('active');
  document.getElementById('tab-login').classList.remove('active');
  document.getElementById('register-form').classList.remove('hidden');
  document.getElementById('login-form').classList.add('hidden');
});

document.getElementById('btn-demo-user').addEventListener('click', () => {
  document.getElementById('login-email').value = 'demo@financetracker.app';
  document.getElementById('login-password').value = 'Demo@1234';
});

document.getElementById('btn-demo-admin').addEventListener('click', () => {
  document.getElementById('login-email').value = 'admin@financetracker.app';
  document.getElementById('login-password').value = 'Admin@1234';
});

document.getElementById('login-form').addEventListener('submit', async (e) => {
  e.preventDefault();
  try {
    const auth = await api('/api/auth/login', {
      method: 'POST',
      body: JSON.stringify({
        email: document.getElementById('login-email').value,
        password: document.getElementById('login-password').value
      })
    });
    setSession(auth);
  } catch (err) {
    showToast(err.message, true);
  }
});

document.getElementById('register-form').addEventListener('submit', async (e) => {
  e.preventDefault();
  try {
    const auth = await api('/api/auth/register', {
      method: 'POST',
      body: JSON.stringify({
        fullName: document.getElementById('reg-name').value,
        email: document.getElementById('reg-email').value,
        password: document.getElementById('reg-password').value,
        currency: document.getElementById('reg-currency').value
      })
    });
    setSession(auth);
    showToast('Account created!');
  } catch (err) {
    showToast(err.message, true);
  }
});

document.getElementById('btn-logout').addEventListener('click', logout);

document.querySelectorAll('.nav-item').forEach(btn => {
  btn.addEventListener('click', () => switchPage(btn.dataset.page));
});

document.getElementById('dash-month').addEventListener('change', loadDashboard);
document.getElementById('btn-dash-all').addEventListener('click', () => {
  document.getElementById('dash-month').value = '';
  loadDashboard();
});

document.getElementById('btn-quick-add').addEventListener('click', () => openTxModal());
document.getElementById('btn-add-tx').addEventListener('click', () => openTxModal());
document.getElementById('btn-close-modal').addEventListener('click', closeTxModal);
document.getElementById('btn-cancel-modal').addEventListener('click', closeTxModal);
document.getElementById('tx-type').addEventListener('change', populateCategorySelects);

document.getElementById('tx-form').addEventListener('submit', async (e) => {
  e.preventDefault();
  const id = document.getElementById('tx-id').value;
  const payload = {
    title: document.getElementById('tx-title').value,
    type: document.getElementById('tx-type').value,
    amount: parseFloat(document.getElementById('tx-amount').value),
    category: document.getElementById('tx-category').value,
    date: new Date(document.getElementById('tx-date').value + 'T12:00:00Z').toISOString(),
    notes: document.getElementById('tx-notes').value || null
  };

  try {
    if (id) {
      await api(`/api/transactions/${id}`, { method: 'PUT', body: JSON.stringify(payload) });
      showToast('Transaction updated');
    } else {
      await api('/api/transactions', { method: 'POST', body: JSON.stringify(payload) });
      showToast('Transaction added');
    }
    closeTxModal();
    await loadDashboard();
    if (!document.getElementById('page-transactions').classList.contains('hidden')) {
      await loadTransactions();
    }
  } catch (err) {
    showToast(err.message, true);
  }
});

['tx-search', 'tx-filter-type', 'tx-filter-category', 'tx-filter-month'].forEach(id => {
  document.getElementById(id).addEventListener('input', loadTransactions);
});

document.getElementById('btn-tx-reset').addEventListener('click', () => {
  document.getElementById('tx-search').value = '';
  document.getElementById('tx-filter-type').value = '';
  document.getElementById('tx-filter-category').value = '';
  document.getElementById('tx-filter-month').value = '';
  loadTransactions();
});

document.getElementById('budget-month').addEventListener('change', loadBudgets);
document.getElementById('budget-form').addEventListener('submit', async (e) => {
  e.preventDefault();
  try {
    await api('/api/budgets', {
      method: 'POST',
      body: JSON.stringify({
        category: document.getElementById('budget-category').value,
        monthlyLimit: parseFloat(document.getElementById('budget-limit').value),
        monthYear: document.getElementById('budget-month').value || currentMonth
      })
    });
    document.getElementById('budget-limit').value = '';
    showToast('Budget saved');
    await loadBudgets();
  } catch (err) {
    showToast(err.message, true);
  }
});

document.getElementById('category-form').addEventListener('submit', async (e) => {
  e.preventDefault();
  try {
    await api('/api/categories', {
      method: 'POST',
      body: JSON.stringify({
        name: document.getElementById('cat-name').value,
        type: document.getElementById('cat-type').value,
        color: document.getElementById('cat-color').value
      })
    });
    document.getElementById('cat-name').value = '';
    showToast('Category added');
    await loadCategories();
    renderCategories();
  } catch (err) {
    showToast(err.message, true);
  }
});

document.getElementById('profile-form').addEventListener('submit', async (e) => {
  e.preventDefault();
  try {
    state.user = await api('/api/auth/profile', {
      method: 'PUT',
      body: JSON.stringify({
        fullName: document.getElementById('prof-name').value,
        currency: document.getElementById('prof-currency').value
      })
    });
    document.getElementById('user-name-label').textContent = state.user.fullName;
    document.getElementById('user-role-label').textContent = `${state.user.role} · ${state.user.currency}`;
    showToast('Profile updated');
  } catch (err) {
    showToast(err.message, true);
  }
});

// Calculator Events
document.getElementById('calc-salary').addEventListener('input', (e) => {
  state.calc.monthlySalary = parseFloat(e.target.value) || 0;
  updateCalcResults();
});

document.getElementById('calc-month').addEventListener('change', (e) => {
  state.calc.monthYear = e.target.value || currentMonth;
  updateCalcResults();
});

document.getElementById('btn-add-bill').addEventListener('click', () => {
  state.calc.bills.push({ name: '', amount: 0 });
  renderCalcBills();
  updateCalcResults();
});

document.querySelectorAll('.chip-btn').forEach(btn => {
  btn.addEventListener('click', () => {
    state.calc.bills.push({ name: btn.dataset.bill, amount: 0 });
    renderCalcBills();
    updateCalcResults();
  });
});

document.querySelectorAll('.split-pill').forEach(btn => {
  btn.addEventListener('click', () => {
    state.calc.splitDays = Number(btn.dataset.days) || 1;
    document.getElementById('calc-custom-days').value = state.calc.splitDays;
    syncSplitPills();
    updateCalcResults();
  });
});

document.getElementById('calc-custom-days').addEventListener('input', (e) => {
  const val = Math.max(1, Math.min(31, parseInt(e.target.value, 10) || 1));
  state.calc.splitDays = val;
  syncSplitPills();
  updateCalcResults();
});

document.getElementById('btn-save-calc').addEventListener('click', async () => {
  try {
    const cleanBills = state.calc.bills
      .filter(b => b.name && b.name.trim().length > 0)
      .map(b => ({ name: b.name.trim(), amount: Math.max(0, Number(b.amount) || 0) }));
    await api('/api/calculator', {
      method: 'PUT',
      body: JSON.stringify({
        monthlySalary: Math.max(0, Number(state.calc.monthlySalary) || 0),
        monthYear: state.calc.monthYear || currentMonth,
        splitDays: Math.max(1, Math.min(31, Number(state.calc.splitDays) || 1)),
        bills: cleanBills
      })
    });
    showToast('Calculator plan saved to database');
  } catch (err) {
    showToast(err.message, true);
  }
});

// Boot
if (state.token) {
  enterApp();
}
