import { useCallback, useEffect, useState } from 'react';
import { api, Configurator, Deployment, getToken, Module, money, Product } from './api';
import { Lang, t } from './i18n';
import type { UiState } from './App';
import CustomQuoteForm from './CustomQuoteForm';

const SECTIONS = ['Labels & Ribbons', 'Printers & Scanners', 'POS & Cash Drawers',
  'IoT, Cloud & SaaS Solutions, International Partners'];
type Tab = 'products' | 'saleslog' | 'excel' | 'sections' | 'history' | 'sync' | 'quotes' | 'customquote' | 'settings';

interface Stats { total: number; toReview: number; hidden: number; onSale: number; qtyToConfirm: number; noMinimum: number; }

export default function AdminPage({ ui, go, onLogout }:
  { ui: UiState; go: (p: string) => void; onLogout: () => void }) {
  const L = ui.lang;
  const [tab, setTab] = useState<Tab>('products');
  const [stats, setStats] = useState<Stats | null>(null);
  const [products, setProducts] = useState<Product[]>([]);
  const [search, setSearch] = useState('');
  const [section, setSection] = useState('');
  const [subGroup, setSubGroup] = useState('');
  const [availability, setAvailability] = useState('');
  const [loc, setLoc] = useState('');
  const [extra, setExtra] = useState('');
  const [editing, setEditing] = useState<Product | 'new' | null>(null);
  const [error, setError] = useState('');
  const [ok, setOk] = useState('');

  const load = useCallback(async () => {
    const q = new URLSearchParams();
    if (search) q.set('search', search);
    if (section) q.set('section', section);
    if (subGroup) q.set('subGroup', subGroup);
    if (availability) q.set('availability', availability);
    if (loc) q.set('location', loc);
    if (extra) q.set('extraFilter', extra);
    try {
      setStats(await api<Stats>('/api/admin/stats'));
      setProducts(await api<Product[]>(`/api/admin/products?${q}`));
    } catch (e) { setError((e as Error).message); }
  }, [search, section, subGroup, availability, loc, extra]);

  useEffect(() => { const id = setTimeout(load, 250); return () => clearTimeout(id); }, [load]);

  const subGroups = [...new Set(products.map(p => p.subGroup))].sort();

  async function act(path: string, method = 'POST', body?: unknown) {
    setError(''); setOk('');
    try {
      await api(path, { method, body: body ? JSON.stringify(body) : undefined });
      await load();
      return true;
    } catch (e) { setError((e as Error).message); return false; }
  }

  async function exportExcel() {
    const resp = await fetch('/api/admin/export-excel',
      { headers: { Authorization: `Bearer ${getToken()}` } });
    const blob = await resp.blob();
    const a = document.createElement('a');
    a.href = URL.createObjectURL(blob);
    a.download = `nudra-inventory-${new Date().toISOString().slice(0, 10)}.xlsx`;
    a.click();
    URL.revokeObjectURL(a.href);
  }

  return (
    <div className="admin-layout">
      <aside className="sidebar">
        <div className="logo-big">NUDRA<small>{t(L, 'technologyAdmin')}</small></div>
        <div className="side-head">{t(L, 'analytics')}</div>
        <button className={`side-item ${tab === 'products' ? 'active' : ''}`} onClick={() => setTab('products')}>▦ {t(L, 'dashboard')}</button>
        <div className="side-head">{t(L, 'sales')}</div>
        <button className={`side-item ${tab === 'products' ? 'active' : ''}`} onClick={() => setTab('products')}>▤ {t(L, 'inventory')}</button>
        <button className={`side-item ${tab === 'saleslog' ? 'active' : ''}`} onClick={() => setTab('saleslog')}>🧾 {t(L, 'salesLog')}</button>
        <button className={`side-item ${tab === 'quotes' ? 'active' : ''}`} onClick={() => setTab('quotes')}>📄 {t(L, 'priceQuotes')}</button>
        <button className={`side-item ${tab === 'customquote' ? 'active' : ''}`} onClick={() => setTab('customquote')}>✎ {t(L, 'customQuote')}</button>
        <button className={`side-item ${tab === 'sync' ? 'active' : ''}`} onClick={() => setTab('sync')}>⟳ {t(L, 'storeSync')}</button>
        <button className={`side-item ${tab === 'settings' ? 'active' : ''}`} onClick={() => setTab('settings')}>⚙ {t(L, 'settings')}</button>
        <button className="side-item" onClick={() => go('/')}>↗ {t(L, 'openSalesView')}</button>
        <div className="side-user">
          <span className="avatar">S</span>
          <span><b>{t(L, 'superAdmin')}</b><br /><small style={{ color: 'var(--muted)' }}>{t(L, 'adminRole')}</small></span>
        </div>
      </aside>

      <div className="admin-main">
        <div className="admin-topbar">
          <b>☰&nbsp; {t(L, 'inventory')}</b>
          <div className="top-actions">
            <button className="icon-btn" onClick={load} title={t(L, 'refresh')}>⟳</button>
            <button className="icon-btn" onClick={ui.toggleDark}>{ui.dark ? '☀' : '☾'}</button>
            <button className="icon-btn" onClick={ui.toggleLang}>{L === 'en' ? 'العربية' : 'English'}</button>
            <button className="icon-btn" onClick={() => go('/')}>↗ {t(L, 'viewSite')}</button>
            <button className="icon-btn" onClick={onLogout} title={t(L, 'logout')}>⎋</button>
          </div>
        </div>

        <div className="admin-body">
          <div className="admin-title">
            <div><h1 style={{ display: 'inline' }}>▦ {t(L, 'inventory')}</h1>
              <span className="sub">{t(L, 'hiddenFromPublic')}</span></div>
            <div className="top-actions">
              <button className="icon-btn" onClick={() => go('/')}>📱 {t(L, 'openSalesView')}</button>
              <button className="icon-btn" onClick={exportExcel}>⬇ {t(L, 'exportExcel')}</button>
              <button className="btn" onClick={() => setEditing('new')}>+ {t(L, 'addProduct')}</button>
            </div>
          </div>

          <div className="tabs">
            {([['products', `▤ ${t(L, 'tabProducts')}`], ['saleslog', `🧾 ${t(L, 'salesLog')}`], ['excel', `⬆ ${t(L, 'tabExcelUpdate')}`],
               ['sections', `▦ ${t(L, 'tabSections')}`], ['history', `◷ ${t(L, 'tabHistory')}`]] as [Tab, string][]).map(([key, label]) => (
              <button key={key} className={`tab ${tab === key ? 'active' : ''}`} onClick={() => setTab(key)}>{label}</button>
            ))}
          </div>

          {error && <div className="error">{error}</div>}
          {ok && <div className="ok-msg">{ok}</div>}

          {tab === 'products' && <>
            <div className="stats">
              <div className="stat"><b>{stats?.total ?? '—'}</b><span>{t(L, 'statProducts')}</span></div>
              <div className="stat warn"><b>{stats?.toReview ?? '—'}</b><span>{t(L, 'statToReview')}</span></div>
              <div className="stat"><b>{stats?.hidden ?? '—'}</b><span>{t(L, 'statHidden')}</span></div>
              <div className="stat"><b>{stats?.onSale ?? '—'}</b><span>{t(L, 'statOnSale')}</span></div>
              <div className="stat"><b>{stats?.qtyToConfirm ?? '—'}</b><span>{t(L, 'statQtyConfirm')}</span></div>
              <div className="stat"><b>{stats?.noMinimum ?? '—'}</b><span>{t(L, 'statNoMinimum')}</span></div>
            </div>

            <div className="admin-filters">
              <input placeholder={t(L, 'searchAdmin')} value={search}
                onChange={e => setSearch(e.target.value)} />
              <select value={section} onChange={e => { setSection(e.target.value); setSubGroup(''); }}>
                <option value="">{t(L, 'allSections')}</option>
                {SECTIONS.map(s => <option key={s} value={s}>{s}</option>)}
              </select>
              <select value={subGroup} onChange={e => setSubGroup(e.target.value)}>
                <option value="">{t(L, 'allSubGroups')}</option>
                {subGroups.map(s => <option key={s} value={s}>{s}</option>)}
              </select>
              <select value={availability} onChange={e => setAvailability(e.target.value)}>
                <option value="">{t(L, 'anyAvailability')}</option>
                <option value="available">{t(L, 'available')}</option>
                <option value="to_confirm">{t(L, 'toConfirm')}</option>
                <option value="out_of_stock">{t(L, 'outOfStock')}</option>
              </select>
              <select value={loc} onChange={e => setLoc(e.target.value)}>
                <option value="">{t(L, 'anyLocation')}</option>
                <option value="Company">{t(L, 'company')}</option>
                <option value="Warehouse">{t(L, 'companyWarehouse')}</option>
                <option value="Sahab">{t(L, 'sahabWarehouse')}</option>
              </select>
              <select value={extra} onChange={e => setExtra(e.target.value)}>
                <option value="">{t(L, 'noExtraFilter')}</option>
                <option value="review">{t(L, 'filterReview')}</option>
                <option value="hidden">{t(L, 'filterHidden')}</option>
                <option value="sale">{t(L, 'filterSale')}</option>
                <option value="pinned">{t(L, 'filterPinned')}</option>
                <option value="no_minimum">{t(L, 'filterNoMinimum')}</option>
                <option value="no_image">{t(L, 'filterNoImage')}</option>
                <option value="no_price">{t(L, 'filterNoPrice')}</option>
                <option value="missing_from_store">{t(L, 'filterMissingStore')}</option>
              </select>
              <button className="icon-btn" onClick={load} title={t(L, 'searchBtn')}>⌕</button>
              <button className="btn" onClick={() => setEditing('new')}>+ {t(L, 'addProduct')}</button>
            </div>
            <p className="hint">{products.length} {t(L, 'shownHint')}</p>

            <div className="table-wrap">
              <table>
                <thead><tr>
                  <th></th><th>{t(L, 'colProduct')}</th><th>{t(L, 'colSectionGroup')}</th><th>{t(L, 'colPriceIncl')}</th><th>{t(L, 'colExTax')}</th>
                  <th>{t(L, 'colDisc')}</th><th>{t(L, 'colMin')}</th><th>{t(L, 'company')}</th><th>{t(L, 'companyWarehouse')}</th>
                  <th>{t(L, 'sahabWarehouse')}</th><th>{t(L, 'colStatus')}</th><th></th>
                </tr></thead>
                <tbody>
                  {products.map(p => (
                    <tr key={p.id} style={p.isActive ? undefined : { opacity: .55 }}>
                      <td>{p.imageUrl ? <img className="thumb" src={p.imageUrl} alt="" loading="lazy" /> : '—'}</td>
                      <td>
                        <div className="pname">{p.nameFull} {p.onSale && <span className="sale-badge">🏷 {t(L, 'sale')}</span>}</div>
                        <div className="psku"><code>{p.sku}</code>{p.size ? ` · ${p.size}` : ''}
                          {p.review ? <span style={{ color: '#d97706' }}> · ⚠ {t(L, 'toReviewBadge')}</span> : ''}
                          {p.missingFromStore ? <span style={{ color: '#dc2626' }}> · {t(L, 'missingFromStore')}</span> : ''}
                        </div>
                      </td>
                      <td>{p.section}<div className="psku">{p.subGroup}</div></td>
                      <td>{money(p.priceIncl)}</td>
                      <td>{money(p.priceExTax)}</td>
                      <td>{p.discountPct ? `${p.discountPct}%` : '—'}</td>
                      <td>{money(p.minPrice)}</td>
                      {(['Company', 'Warehouse', 'Sahab'] as const).map(location => {
                        const qty = location === 'Company' ? p.qtyCompany
                          : location === 'Warehouse' ? p.qtyWarehouse : p.qtySahab;
                        return (
                          <td key={location}>
                            <span className="stepper">
                              <button onClick={() => act(`/api/admin/products/${p.id}/stock`, 'POST', { location, delta: -1 })}>−</button>
                              <b>{qty}</b>
                              <button onClick={() => act(`/api/admin/products/${p.id}/stock`, 'POST', { location, delta: 1 })}>+</button>
                            </span>
                          </td>
                        );
                      })}
                      <td>
                        <span className={`badge ${p.isActive ? p.availability : 'hidden'}`}>
                          {!p.isActive ? t(L, 'hiddenBadge') : p.availability === 'available' ? t(L, 'available') : p.availability === 'out_of_stock' ? t(L, 'outOfStock') : t(L, 'toConfirm')}
                        </span>
                        <div className="status-total">{t(L, 'totalWord')} {p.totalQty} {p.unit}
                          {p.totalLabelsKnown ? ` · ${p.totalLabelsKnown.toLocaleString()} ${t(L, 'labelsWord')}` : ''}</div>
                      </td>
                      <td>
                        <div className="row-actions">
                          <button title={t(L, 'edit')} onClick={() => setEditing(p)}>✎</button>
                          <button title={p.isActive ? t(L, 'hideFromSales') : t(L, 'showInSales')}
                            className={p.isActive ? '' : 'on'}
                            onClick={() => act(`/api/admin/products/${p.id}/toggle/hidden`)}>👁</button>
                          <button title={t(L, 'pinToTop')} className={p.isPinned ? 'on' : ''}
                            onClick={() => act(`/api/admin/products/${p.id}/toggle/pinned`)}>📌</button>
                          <button title={t(L, 'onSaleTitle')} className={p.onSale ? 'on sale-on' : ''}
                            onClick={async () => {
                              if (await act(`/api/admin/products/${p.id}/toggle/sale`))
                                setOk(`${p.sku} ${p.onSale ? t(L, 'saleOffMsg') : t(L, 'saleOnMsg')}`);
                            }}>🏷</button>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </>}

          {tab === 'saleslog' && <LogTable kind="sales" L={L} />}
          {tab === 'history' && <LogTable kind="audit" L={L} />}
          {tab === 'excel' && <ExcelTab L={L} onDone={(msg) => { setOk(msg); load(); }} onError={setError} />}
          {tab === 'sections' && <SectionsTab products={products} L={L} />}
          {tab === 'sync' && <SyncTab L={L} onError={setError} onOk={setOk} />}
          {tab === 'quotes' && <QuotesTab L={L} />}
          {tab === 'customquote' && <CustomQuoteForm L={L} endpoint="/api/admin/custom-quote/pdf" onError={setError} onOk={setOk} />}
          {tab === 'settings' && <SettingsTab L={L} onError={setError} onOk={setOk} />}
        </div>
      </div>

      {editing && (
        <ProductEditor L={L} product={editing === 'new' ? null : editing}
          onClose={() => setEditing(null)}
          onSaved={() => { setEditing(null); load(); }}
          onDeleted={() => { setEditing(null); load(); }} />
      )}
    </div>
  );
}

function LogTable({ kind, L }: { kind: 'sales' | 'audit'; L: Lang }) {
  const [rows, setRows] = useState<any[]>([]);
  useEffect(() => {
    api<any[]>(kind === 'sales' ? '/api/admin/sales-log' : '/api/admin/change-history')
      .then(setRows).catch(() => {});
  }, [kind]);
  return (
    <div className="table-wrap"><table>
      <thead><tr><th>{t(L, 'colWhen')}</th>{kind === 'sales'
        ? <><th>SKU</th><th>{t(L, 'colProduct')}</th><th>{t(L, 'colLocation')}</th><th>{t(L, 'colQty')}</th><th>{t(L, 'colUnit')}</th><th>{t(L, 'colTotalIncl')}</th><th>{t(L, 'colBy')}</th></>
        : <><th>{t(L, 'colActor')}</th><th>{t(L, 'colAction')}</th><th>{t(L, 'colEntity')}</th><th>{t(L, 'colKey')}</th><th>{t(L, 'colDetails')}</th></>}</tr></thead>
      <tbody>
        {rows.map(r => (
          <tr key={r.id}>
            <td>{new Date(r.createdAt).toLocaleString()}</td>
            {kind === 'sales' ? <>
              <td>{r.skuSnapshot}</td><td>{r.nameSnapshot}</td><td>{r.location}</td>
              <td>{r.quantity}</td><td>{money(r.unitPriceIncl)}</td><td>{money(r.totalIncl)}</td><td>{r.createdBy}</td>
            </> : <>
              <td>{r.actor}</td><td>{r.action}</td><td>{r.entity}</td><td>{r.entityKey}</td><td>{r.details}</td>
            </>}
          </tr>
        ))}
        {rows.length === 0 && <tr><td colSpan={8} style={{ color: 'var(--muted)' }}>{t(L, 'nothingYet')}</td></tr>}
      </tbody>
    </table></div>
  );
}

function ExcelTab({ L, onDone, onError }: { L: Lang; onDone: (m: string) => void; onError: (m: string) => void }) {
  const [busy, setBusy] = useState(false);
  async function upload(file: File) {
    setBusy(true);
    try {
      const form = new FormData();
      form.append('file', file);
      const r = await api<{ rows: number; created: number; updated: number; warnings: string[] }>(
        '/api/admin/import-excel', { method: 'POST', body: form });
      onDone(t(L, 'importedMsg').replace('{rows}', String(r.rows))
          .replace('{created}', String(r.created)).replace('{updated}', String(r.updated)) +
        (r.warnings.length ? ` ${t(L, 'warningsWord')}: ${r.warnings.join('; ')}` : ''));
    } catch (e) { onError((e as Error).message); }
    setBusy(false);
  }
  return (
    <div className="stat" style={{ maxWidth: 640 }}>
      <h3 style={{ marginTop: 0 }}>{t(L, 'excelTitle')}</h3>
      <p style={{ color: 'var(--muted)' }}>{t(L, 'excelBody')}</p>
      <input type="file" accept=".xlsx,.csv" disabled={busy}
        onChange={e => e.target.files?.[0] && upload(e.target.files[0])} />
      {busy && <p>{t(L, 'importing')}</p>}
    </div>
  );
}

function SectionsTab({ products, L }: { products: Product[]; L: Lang }) {
  return (
    <div className="stats" style={{ gridTemplateColumns: 'repeat(2, 1fr)' }}>
      {SECTIONS.map(s => {
        const inSection = products.filter(p => p.section === s);
        const groups = [...new Set(inSection.map(p => p.subGroup))];
        return (
          <div className="stat" key={s}>
            <b>{inSection.filter(p => p.isActive).length}</b>
            <span>{s} {t(L, 'visibleWord')} · {inSection.length} {t(L, 'totalLower')}</span>
            <div style={{ marginTop: 10, color: 'var(--muted)', fontSize: 14 }}>
              {groups.map(g => <div key={g}>{g}: {inSection.filter(p => p.subGroup === g && p.isActive).length}</div>)}
            </div>
          </div>
        );
      })}
    </div>
  );
}

function SyncTab({ L, onError, onOk }: { L: Lang; onError: (m: string) => void; onOk: (m: string) => void }) {
  const [runs, setRuns] = useState<any[]>([]);
  const [interval, setIntervalMinutes] = useState(30);
  const [busy, setBusy] = useState(false);
  const load = useCallback(() => {
    api<any[]>('/api/admin/sync-runs').then(setRuns).catch(() => {});
    api<{ minutes: number }>('/api/admin/settings/sync-interval')
      .then(r => setIntervalMinutes(r.minutes)).catch(() => {});
  }, []);
  useEffect(load, [load]);

  async function syncNow() {
    setBusy(true);
    try {
      const r = await api<any>('/api/admin/sync-now', { method: 'POST' });
      onOk(t(L, 'syncResult').replace('{status}', r.status).replace('{seen}', String(r.seen))
        .replace('{created}', String(r.created)).replace('{updated}', String(r.updated))
        .replace('{missing}', String(r.missing)));
      load();
    } catch (e) { onError((e as Error).message); }
    setBusy(false);
  }
  return (
    <div>
      <div className="stat" style={{ maxWidth: 720, marginBottom: 18 }}>
        <h3 style={{ marginTop: 0 }}>{t(L, 'storeSync')}</h3>
        <p style={{ color: 'var(--muted)' }}>{t(L, 'syncBody')}</p>
        <div style={{ display: 'flex', gap: 10, alignItems: 'center', flexWrap: 'wrap' }}>
          <button className="btn" disabled={busy} onClick={syncNow}>{busy ? t(L, 'syncing') : t(L, 'syncNow')}</button>
          <label>{t(L, 'everyWord')} <input type="number" min={5} value={interval} style={{ width: 80 }}
            onChange={e => setIntervalMinutes(Number(e.target.value))} /> {t(L, 'minutesWord')}</label>
          <button className="btn secondary" onClick={async () => {
            try {
              await api('/api/admin/settings/sync-interval',
                { method: 'PUT', body: JSON.stringify({ minutes: interval }) });
              onOk(t(L, 'syncIntervalSaved'));
            } catch (e) { onError((e as Error).message); }
          }}>{t(L, 'saveInterval')}</button>
        </div>
      </div>
      <div className="table-wrap"><table>
        <thead><tr><th>{t(L, 'colStarted')}</th><th>{t(L, 'colStatus')}</th><th>{t(L, 'colSeen')}</th><th>{t(L, 'colCreated')}</th><th>{t(L, 'colUpdated')}</th><th>{t(L, 'colMissing')}</th><th>{t(L, 'colChanges')}</th></tr></thead>
        <tbody>
          {runs.map(r => (
            <tr key={r.id}>
              <td>{new Date(r.startedAt).toLocaleString()}</td><td>{r.status}</td>
              <td>{r.productsSeen}</td><td>{r.created}</td><td>{r.updated}</td><td>{r.missing}</td>
              <td style={{ fontSize: 13 }}>{(r.changes ?? []).slice(0, 8)
                .map((c: any) => `${c.sku ?? ''} ${c.changeType}: ${c.details}`).join(' · ')}
                {r.message ? ` ${r.message}` : ''}</td>
            </tr>
          ))}
          {runs.length === 0 && <tr><td colSpan={7} style={{ color: 'var(--muted)' }}>{t(L, 'noSyncRuns')}</td></tr>}
        </tbody>
      </table></div>
    </div>
  );
}

function QuotesTab({ L }: { L: Lang }) {
  const [quotes, setQuotes] = useState<any[]>([]);
  useEffect(() => { api<any[]>('/api/sales/quotes').then(setQuotes).catch(() => {}); }, []);
  return (
    <div className="table-wrap"><table>
      <thead><tr><th>{t(L, 'colQuote')}</th><th>{t(L, 'colCustomer')}</th><th>{t(L, 'colItems')}</th><th>{t(L, 'colTotalIncl')}</th><th>{t(L, 'colMonthly')}</th><th>{t(L, 'colYearly')}</th><th>{t(L, 'colBy')}</th><th>{t(L, 'colWhen')}</th><th></th></tr></thead>
      <tbody>
        {quotes.map(q => (
          <tr key={q.id}>
            <td>{q.quoteNumber}</td><td>{q.customerName}</td><td>{q.items?.length ?? 0}</td>
            <td>{money(q.totalIncl)}</td><td>{money(q.monthlyTotal)}</td><td>{money(q.yearlyTotal)}</td>
            <td>{q.createdBy}</td><td>{new Date(q.createdAt).toLocaleString()}</td>
            <td><div className="pdf-actions">
              <a className="btn secondary" href={`/api/sales/quotes/${q.id}/pdf?lang=ar`} download>
                PDF عربي</a>
              <a className="btn secondary" href={`/api/sales/quotes/${q.id}/pdf?lang=en`} download>
                PDF English</a>
            </div></td>
          </tr>
        ))}
        {quotes.length === 0 && <tr><td colSpan={9} style={{ color: 'var(--muted)' }}>{t(L, 'noQuotes')}</td></tr>}
      </tbody>
    </table></div>
  );
}


function SettingsTab({ L, onError, onOk }: { L: Lang; onError: (m: string) => void; onOk: (m: string) => void }) {
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  return (
    <div className="stat" style={{ maxWidth: 520 }}>
      <h3 style={{ marginTop: 0 }}>{t(L, 'sharedSalesLogin')}</h3>
      <p style={{ color: 'var(--muted)' }}>{t(L, 'sharedSalesLoginBody')}</p>
      <div className="form-grid" style={{ gridTemplateColumns: '1fr' }}>
        <div><label>{t(L, 'salesEmail')}</label>
          <input type="email" value={email} onChange={e => setEmail(e.target.value)} /></div>
        <div><label>{t(L, 'salesPassword')}</label>
          <input type="password" value={password} onChange={e => setPassword(e.target.value)} /></div>
      </div>
      <div style={{ marginTop: 16 }}>
        <button className="btn" onClick={async () => {
          try {
            await api('/api/auth/sales-login', {
              method: 'POST', body: JSON.stringify({ email, password, displayName: 'Sales' }) });
            onOk(t(L, 'salesLoginSaved')); setPassword('');
          } catch (e) { onError((e as Error).message); }
        }}>{t(L, 'saveSalesLogin')}</button>
      </div>
    </div>
  );
}

function ProductEditor({ L, product, onClose, onSaved, onDeleted }: {
  L: Lang; product: Product | null; onClose: () => void; onSaved: () => void; onDeleted: () => void;
}) {
  const [f, setF] = useState({
    sku: product?.sku ?? '', barcode: product?.barcode ?? '', section: product?.section ?? SECTIONS[0],
    subGroup: product?.subGroup ?? '', brand: product?.brand ?? '', nameFull: product?.nameFull ?? '',
    nameAr: product?.nameAr ?? '', size: product?.size ?? '', unit: product?.unit ?? 'piece',
    labelsPerRoll: product?.labelsPerRoll ?? '', imageUrl: product?.imageUrl ?? '',
    priceIncl: product?.priceIncl ?? '', taxRatePct: product?.taxRatePct ?? 16,
    discountPct: product?.discountPct ?? 0, dealerPrice: product?.dealerPrice ?? '',
    minPrice: product?.minPrice ?? '', costPrice: product?.costPrice ?? '',
    qtyCompany: product?.qtyCompany ?? 0, qtyWarehouse: product?.qtyWarehouse ?? 0,
    qtySahab: product?.qtySahab ?? 0, availability: product?.availability ?? 'to_confirm',
    isActive: product?.isActive ?? true, onSale: product?.onSale ?? false,
    isPinned: product?.isPinned ?? false, condition: product?.condition ?? '',
    review: product?.review ?? '', description: product?.description ?? '',
    noteForSales: product?.noteForSales ?? '', supplier: product?.supplier ?? '',
  });
  const [error, setError] = useState('');
  const [uploading, setUploading] = useState(false);
  const [confirmSku, setConfirmSku] = useState('');
  const set = (k: string, v: unknown) => setF({ ...f, [k]: v });
  const num = (v: unknown) => v === '' || v === null ? null : Number(v);

  async function save() {
    setError('');
    const body = {
      ...f, labelsPerRoll: num(f.labelsPerRoll), priceIncl: num(f.priceIncl),
      dealerPrice: num(f.dealerPrice), minPrice: num(f.minPrice), costPrice: num(f.costPrice),
      taxRatePct: Number(f.taxRatePct), discountPct: Number(f.discountPct),
      qtyCompany: Number(f.qtyCompany), qtyWarehouse: Number(f.qtyWarehouse), qtySahab: Number(f.qtySahab),
      barcode: f.barcode || null, brand: f.brand || null, nameAr: f.nameAr || null,
      size: f.size || null, imageUrl: f.imageUrl || null, condition: f.condition || null,
      review: f.review || null, description: f.description || null,
      noteForSales: f.noteForSales || null, supplier: f.supplier || null,
    };
    try {
      if (product) await api(`/api/admin/products/${product.id}`, { method: 'PUT', body: JSON.stringify(body) });
      else await api('/api/admin/products', { method: 'POST', body: JSON.stringify(body) });
      onSaved();
    } catch (e) { setError((e as Error).message); }
  }

  async function uploadImage(file: File) {
    setError(''); setUploading(true);
    try {
      const fd = new FormData();
      fd.append('file', file);
      const r = await api<{ imageUrl: string }>('/api/admin/products/image',
        { method: 'POST', body: fd });
      set('imageUrl', r.imageUrl);
    } catch (e) { setError((e as Error).message); }
    finally { setUploading(false); }
  }

  async function remove() {
    if (!product) return;
    setError('');
    try {
      await api(`/api/admin/products/${product.id}`,
        { method: 'DELETE', body: JSON.stringify({ confirmSku }) });
      onDeleted();
    } catch (e) { setError((e as Error).message); }
  }

  const field = (label: string, key: string, type = 'text', step?: string) => (
    <div><label>{label}</label>
      <input type={type} step={step} value={(f as any)[key]}
        onChange={e => set(key, e.target.value)} /></div>
  );

  return (
    <div className="overlay" onClick={onClose}>
      <div className="modal" style={{ maxWidth: 860 }} onClick={e => e.stopPropagation()}>
        <h2>{product ? `${t(L, 'editProduct')} ${product.sku}` : t(L, 'addFromScratch')}</h2>
        {error && <div className="error">{error}</div>}
        <div className="form-grid">
          {field('SKU *', 'sku')}{field('Barcode', 'barcode')}
          <div><label>{t(L, 'sectionLabel')}</label>
            <select value={f.section} onChange={e => set('section', e.target.value)}>
              {SECTIONS.map(s => <option key={s} value={s}>{s}</option>)}
            </select></div>
          {field(t(L, 'subGroupLabel'), 'subGroup')}
          {field(t(L, 'brandLabel'), 'brand')}{field(t(L, 'sizeLabel'), 'size')}
          <div style={{ gridColumn: '1 / -1' }}><label>{t(L, 'fullNameLabel')}</label>
            <input value={f.nameFull} onChange={e => set('nameFull', e.target.value)} /></div>
          {field(t(L, 'arabicNameLabel'), 'nameAr')}{field(t(L, 'unitLabel'), 'unit')}
          {field(t(L, 'labelsPerRollLabel'), 'labelsPerRoll', 'number')}
          <div style={{ gridColumn: '1 / -1' }}>
            <label>{t(L, 'productImageLabel')}</label>
            <div style={{ display: 'flex', gap: 14, alignItems: 'center', flexWrap: 'wrap' }}>
              {f.imageUrl
                ? <img src={f.imageUrl} alt="" style={{
                    width: 110, height: 110, objectFit: 'contain',
                    border: '1px solid var(--line)', borderRadius: 10, background: '#fff' }} />
                : <div style={{
                    width: 110, height: 110, display: 'grid', placeItems: 'center',
                    border: '1px dashed var(--line)', borderRadius: 10, opacity: .65 }}>
                    {t(L, 'noImage')}</div>}
              <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
                <label className="btn secondary" style={{ cursor: uploading ? 'wait' : 'pointer', textAlign: 'center' }}>
                  {uploading ? t(L, 'uploadingImage')
                    : f.imageUrl ? t(L, 'replaceImage') : t(L, 'uploadImage')}
                  <input type="file" accept="image/jpeg,image/png,image/webp,image/gif"
                    style={{ display: 'none' }} disabled={uploading}
                    onChange={e => { const file = e.target.files?.[0]; if (file) uploadImage(file); e.target.value = ''; }} />
                </label>
                {f.imageUrl && (
                  <button type="button" className="btn danger" disabled={uploading}
                    onClick={() => set('imageUrl', '')}>{t(L, 'removeImage')}</button>)}
              </div>
            </div>
            <label style={{ marginTop: 10 }}>{t(L, 'imageUrlLabel')}</label>
            <input value={f.imageUrl} onChange={e => set('imageUrl', e.target.value)} />
          </div>
          {field(t(L, 'priceInclLabel'), 'priceIncl', 'number', '0.01')}
          {field(t(L, 'taxPctLabel'), 'taxRatePct', 'number', '0.01')}
          {field(t(L, 'discountLabel'), 'discountPct', 'number', '0.1')}
          {field(t(L, 'minPriceLabel'), 'minPrice', 'number', '0.01')}
          {field(t(L, 'dealerPriceLabel'), 'dealerPrice', 'number', '0.01')}
          {field(t(L, 'costPriceLabel'), 'costPrice', 'number', '0.01')}
          {field(t(L, 'qtyCompanyLabel'), 'qtyCompany', 'number')}
          {field(t(L, 'qtyWarehouseLabel'), 'qtyWarehouse', 'number')}
          {field(t(L, 'qtySahabLabel'), 'qtySahab', 'number')}
          <div><label>{t(L, 'availabilityLabel')}</label>
            <select value={f.availability} onChange={e => set('availability', e.target.value)}>
              <option value="available">{t(L, 'available')}</option>
              <option value="to_confirm">{t(L, 'toConfirm')}</option>
              <option value="out_of_stock">{t(L, 'outOfStock')}</option>
            </select></div>
          {field(t(L, 'conditionLabel'), 'condition')}{field(t(L, 'supplierLabel'), 'supplier')}
          <div style={{ gridColumn: '1 / -1' }}><label>{t(L, 'reviewFlagLabel')}</label>
            <input value={f.review} onChange={e => set('review', e.target.value)} /></div>
          <div style={{ gridColumn: '1 / -1' }}><label>{t(L, 'specsLabel')}</label>
            <textarea rows={4} value={f.description} onChange={e => set('description', e.target.value)} /></div>
          <div style={{ gridColumn: '1 / -1' }}><label>{t(L, 'noteForSalesLabel')}</label>
            <input value={f.noteForSales} onChange={e => set('noteForSales', e.target.value)} /></div>
        </div>
        <div style={{ display: 'flex', gap: 18, marginTop: 14, flexWrap: 'wrap' }}>
          <label><input type="checkbox" checked={f.isActive}
            onChange={e => set('isActive', e.target.checked)} /> {t(L, 'visibleInSales')}</label>
          <label><input type="checkbox" checked={f.onSale}
            onChange={e => set('onSale', e.target.checked)} /> {t(L, 'onSaleLabel')}</label>
          <label><input type="checkbox" checked={f.isPinned}
            onChange={e => set('isPinned', e.target.checked)} /> {t(L, 'pinnedLabel')}</label>
        </div>

        {product && product.section.startsWith('IoT') && <ConfiguratorEditor L={L} product={product} />}

        <div className="row">
          <button className="btn" onClick={save}>{t(L, 'saveProduct')}</button>
          <button className="btn secondary" onClick={onClose}>{t(L, 'cancel')}</button>
        </div>

        {product && (
          <div style={{ marginTop: 26, borderTop: '1px solid var(--line)', paddingTop: 16 }}>
            <h3 style={{ color: '#dc2626' }}>{t(L, 'deleteCompletely')}</h3>
            <p style={{ color: 'var(--muted)', fontSize: 14 }}>
              {t(L, 'deleteBody').replace('{sku}', product.sku)}</p>
            <div style={{ display: 'flex', gap: 10 }}>
              <input value={confirmSku} onChange={e => setConfirmSku(e.target.value)} placeholder={product.sku} />
              <button className="btn danger" disabled={confirmSku !== product.sku} onClick={remove}>
                {t(L, 'deleteProduct')}</button>
            </div>
          </div>
        )}
      </div>
    </div>
  );
}

/** Admin pricing for IoT/software: localhost vs cloud + feature modules. */
function ConfiguratorEditor({ L, product }: { L: Lang; product: Product }) {
  const [config, setConfig] = useState<Configurator | null>(null);
  const [error, setError] = useState('');
  const load = useCallback(() => {
    api<Configurator>(`/api/catalog/${product.id}/configurator`).then(setConfig).catch(() => {});
  }, [product.id]);
  useEffect(load, [load]);

  async function saveDeployment(d: Deployment) {
    try { await api(`/api/admin/deployments/${d.id}`, { method: 'PUT', body: JSON.stringify(d) }); load(); }
    catch (e) { setError((e as Error).message); }
  }
  async function saveModule(m: Module) {
    try { await api(`/api/admin/modules/${m.id}`, { method: 'PUT', body: JSON.stringify(m) }); load(); }
    catch (e) { setError((e as Error).message); }
  }
  const priceInput = (value: number | undefined, onChange: (v: number | undefined) => void) => (
    <input type="number" step="0.01" min={0} placeholder={t(L, 'toConfirmPlaceholder')} style={{ width: 110 }}
      value={value ?? ''} onChange={e => onChange(e.target.value === '' ? undefined : Number(e.target.value))} />
  );

  if (!config) return null;
  return (
    <div style={{ marginTop: 26, borderTop: '1px solid var(--line)', paddingTop: 16 }}>
      <h3>{t(L, 'softwarePricing')}</h3>
      <p style={{ color: 'var(--muted)', fontSize: 14 }}>{t(L, 'softwarePricingBody')}</p>
      {error && <div className="error">{error}</div>}
      {config.deployments.map(d => (
        <div key={d.id} style={{ display: 'flex', gap: 8, alignItems: 'center', flexWrap: 'wrap', margin: '8px 0' }}>
          <b style={{ minWidth: 190 }}>{L === 'ar' && d.nameAr ? d.nameAr : d.nameEn}</b>
          <label>{t(L, 'oneTime')} {priceInput(d.oneTimePrice, v => setConfig({ ...config, deployments: config.deployments.map(x => x.id === d.id ? { ...x, oneTimePrice: v } : x) }))}</label>
          <label>{t(L, 'monthly')} {priceInput(d.monthlyPrice, v => setConfig({ ...config, deployments: config.deployments.map(x => x.id === d.id ? { ...x, monthlyPrice: v } : x) }))}</label>
          <label>{t(L, 'yearly')} {priceInput(d.yearlyPrice, v => setConfig({ ...config, deployments: config.deployments.map(x => x.id === d.id ? { ...x, yearlyPrice: v } : x) }))}</label>
          <label><input type="checkbox" checked={d.isActive}
            onChange={e => setConfig({ ...config, deployments: config.deployments.map(x => x.id === d.id ? { ...x, isActive: e.target.checked } : x) })} /> {t(L, 'activeLabel')}</label>
          <button className="btn secondary" onClick={() => saveDeployment(
            config.deployments.find(x => x.id === d.id)!)}>{t(L, 'save')}</button>
        </div>
      ))}
      {config.modules.map(m => (
        <div key={m.id} style={{ display: 'flex', gap: 8, alignItems: 'center', flexWrap: 'wrap', margin: '8px 0' }}>
          <b style={{ minWidth: 190 }}>{L === 'ar' && m.nameAr ? m.nameAr : m.nameEn}</b>
          <select value={m.pricingType} onChange={e => setConfig({ ...config, modules: config.modules.map(x => x.id === m.id ? { ...x, pricingType: e.target.value } : x) })}>
            <option value="optional">{t(L, 'optionalLabel')}</option>
            <option value="included">{t(L, 'includedLabel')}</option>
            <option value="required">{t(L, 'requiredLabel')}</option>
          </select>
          <select value={m.pricingUnit} onChange={e => setConfig({ ...config, modules: config.modules.map(x => x.id === m.id ? { ...x, pricingUnit: e.target.value } : x) })}>
            <option value="flat">{t(L, 'flatLabel')}</option>
            <option value="per_user">{t(L, 'perUserLabel')}</option>
            <option value="per_branch">{t(L, 'perBranchLabel')}</option>
            <option value="per_device">{t(L, 'perDeviceLabel')}</option>
          </select>
          <label>{t(L, 'oneTime')} {priceInput(m.oneTimePrice, v => setConfig({ ...config, modules: config.modules.map(x => x.id === m.id ? { ...x, oneTimePrice: v } : x) }))}</label>
          <label>{t(L, 'monthly')} {priceInput(m.monthlyPrice, v => setConfig({ ...config, modules: config.modules.map(x => x.id === m.id ? { ...x, monthlyPrice: v } : x) }))}</label>
          <label>{t(L, 'yearly')} {priceInput(m.yearlyPrice, v => setConfig({ ...config, modules: config.modules.map(x => x.id === m.id ? { ...x, yearlyPrice: v } : x) }))}</label>
          <label><input type="checkbox" checked={m.isActive}
            onChange={e => setConfig({ ...config, modules: config.modules.map(x => x.id === m.id ? { ...x, isActive: e.target.checked } : x) })} /> {t(L, 'activeLabel')}</label>
          <button className="btn secondary" onClick={() => saveModule(
            config.modules.find(x => x.id === m.id)!)}>{t(L, 'save')}</button>
        </div>
      ))}
      <div style={{ display: 'flex', gap: 8, marginTop: 10 }}>
        <button className="btn secondary" onClick={async () => {
          await api(`/api/admin/products/${product.id}/deployments`, { method: 'POST', body: JSON.stringify({
            id: '00000000-0000-0000-0000-000000000000', productId: product.id, nameEn: 'New deployment',
            isActive: false, isDefault: false, sortOrder: 99 }) });
          load();
        }}>{t(L, 'addDeployment')}</button>
        <button className="btn secondary" onClick={async () => {
          await api(`/api/admin/products/${product.id}/modules`, { method: 'POST', body: JSON.stringify({
            id: '00000000-0000-0000-0000-000000000000', productId: product.id, nameEn: 'New module',
            kind: 'module', pricingType: 'optional', pricingUnit: 'flat',
            isActive: false, defaultSelected: false, sortOrder: 99 }) });
          load();
        }}>{t(L, 'addModule')}</button>
      </div>
    </div>
  );
}
