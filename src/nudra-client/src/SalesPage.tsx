import { useCallback, useEffect, useMemo, useState } from 'react';
import { api, CatalogResult, ConfigureResult, Configurator, getRole, getToken, money, Product } from './api';
import { t } from './i18n';
import type { UiState } from './App';
import CustomQuoteForm from './CustomQuoteForm';

interface QuoteLine {
  product: Product; quantity: number; unitPriceIncl: number; discountPct: number;
  configurationJson?: string; configOneTime?: number; configMonthly?: number; configYearly?: number;
  summary?: string;
}

export default function SalesPage({ ui, go, onLogout }:
  { ui: UiState; go: (p: string) => void; onLogout: () => void }) {
  const L = ui.lang;
  const [data, setData] = useState<CatalogResult | null>(null);
  const [search, setSearch] = useState('');
  const [section, setSection] = useState<string>('');
  const [subGroup, setSubGroup] = useState('');
  const [saleOnly, setSaleOnly] = useState(false);
  const [availability, setAvailability] = useState('');
  const [locFilter, setLocFilter] = useState('');
  const [size, setSize] = useState('');
  const [sort, setSort] = useState('featured');
  const [selected, setSelected] = useState<Product | null>(null);
  const [quote, setQuote] = useState<QuoteLine[]>([]);
  const [showQuote, setShowQuote] = useState(false);
  const [showCustomQuote, setShowCustomQuote] = useState(false);
  const [ok, setOk] = useState('');
  const [error, setError] = useState('');

  const load = useCallback(async () => {
    const q = new URLSearchParams();
    if (search) q.set('search', search);
    if (section) q.set('section', section);
    if (subGroup) q.set('subGroup', subGroup);
    if (saleOnly) q.set('saleOnly', 'true');
    if (availability) q.set('availability', availability);
    if (locFilter) q.set('location', locFilter);
    if (size) q.set('size', size);
    q.set('sort', sort);
    try { setData(await api<CatalogResult>(`/api/catalog?${q}`)); }
    catch (e) { setError((e as Error).message); }
  }, [search, section, subGroup, saleOnly, availability, locFilter, size, sort]);

  useEffect(() => { const id = setTimeout(load, 250); return () => clearTimeout(id); }, [load]);
  // Deep link /?product=SKU opens that product (copyable link for IT/sales).
  useEffect(() => {
    const sku = new URLSearchParams(window.location.search).get('product');
    if (sku && data && !selected) {
      const p = data.products.find(x => x.sku === sku);
      if (p) setSelected(p);
    }
  }, [data]); // eslint-disable-line react-hooks/exhaustive-deps

  const groups = useMemo(() => {
    const map = new Map<string, Product[]>();
    for (const p of data?.products ?? []) {
      if (!map.has(p.subGroup)) map.set(p.subGroup, []);
      map.get(p.subGroup)!.push(p);
    }
    return [...map.entries()];
  }, [data]);

  return (
    <div className="sales-wrap">
      <div className="topbar">
        <div className="brand"><span className="logo">NUDRA</span><h1>{t(L, 'salesStock')}</h1></div>
        <div className="top-actions">
          {/* Admin button at the top of the first page, as before. */}
          <button className="icon-btn" title={t(L, 'admin')} onClick={() => go('/admin')}>⚙ {t(L, 'admin')}</button>
          <button className="icon-btn" title={t(L, 'quote')} onClick={() => setShowQuote(true)}>
            🧾 {t(L, 'quote')}{quote.length > 0 ? ` (${quote.length})` : ''}
          </button>
          <button className="icon-btn" title={t(L, 'customQuote')} onClick={() => { setError(''); setOk(''); setShowCustomQuote(true); }}>
            ✎ {t(L, 'customQuote')}
          </button>
          <button className="icon-btn" onClick={ui.toggleDark} title={t(L, 'darkMode')}>{ui.dark ? '☀' : '☾'}</button>
          <button className="icon-btn" onClick={ui.toggleLang}>{L === 'en' ? 'العربية' : 'English'}</button>
          {getToken() && <button className="icon-btn" onClick={onLogout} title={t(L, 'logout')}>⎋</button>}
        </div>
      </div>

      <div className="search-box">
        <span className="mag">⌕</span>
        <input placeholder={t(L, 'search')} value={search} onChange={e => setSearch(e.target.value)} />
      </div>

      {error && <div className="error">{error}</div>}

      <div className="pills">
        <button className={`pill ${section === '' && !saleOnly ? 'active' : ''}`}
          onClick={() => { setSection(''); setSubGroup(''); setSaleOnly(false); }}>
          {t(L, 'all')}<span className="count">{data?.totalVisible ?? ''}</span>
        </button>
        {(data?.sections ?? []).map(s => (
          <button key={s.section} className={`pill ${section === s.section && !saleOnly ? 'active' : ''}`}
            onClick={() => { setSection(s.section); setSubGroup(''); setSaleOnly(false); }}>
            {s.section}<span className="count">{s.count}</span>
          </button>
        ))}
      </div>

      <hr className="divider" />
      <div className="pills">
        <button className={`pill sale ${saleOnly ? 'active' : ''}`}
          onClick={() => { setSaleOnly(!saleOnly); setSubGroup(''); }}>
          🏷 {t(L, 'sale')}<span className="count">{data?.saleCount ?? ''}</span>
        </button>
      </div>
      <div className="pills scroll" style={{ marginTop: 10 }}>
        <button className={`pill sub ${subGroup === '' ? 'active' : ''}`} onClick={() => setSubGroup('')}>
          {t(L, 'all')}
        </button>
        {(data?.subGroups ?? []).map(g => (
          <button key={g.subGroup} className={`pill sub ${subGroup === g.subGroup ? 'active' : ''}`}
            onClick={() => setSubGroup(g.subGroup)}>
            {g.subGroup}<span className="count">{g.count}</span>
          </button>
        ))}
      </div>

      <div className="filters">
        <select value={availability} onChange={e => setAvailability(e.target.value)}>
          <option value="">{t(L, 'anyAvailability')}</option>
          <option value="available">{t(L, 'available')}</option>
          <option value="to_confirm">{t(L, 'toConfirm')}</option>
          <option value="out_of_stock">{t(L, 'outOfStock')}</option>
        </select>
        <select value={locFilter} onChange={e => setLocFilter(e.target.value)}>
          <option value="">{t(L, 'anyLocation')}</option>
          <option value="Company">{t(L, 'company')}</option>
          <option value="Warehouse">{t(L, 'warehouse')}</option>
          <option value="Sahab">{t(L, 'sahab')}</option>
        </select>
        <select value={size} onChange={e => setSize(e.target.value)}>
          <option value="">{t(L, 'anySize')}</option>
          {(data?.sizes ?? []).map(s => <option key={s} value={s}>{s}</option>)}
        </select>
        <select value={sort} onChange={e => setSort(e.target.value)}>
          <option value="featured">{t(L, 'featuredFirst')}</option>
          <option value="name">{t(L, 'sortName')}</option>
          <option value="price_asc">{t(L, 'sortPriceAsc')}</option>
          <option value="price_desc">{t(L, 'sortPriceDesc')}</option>
          <option value="qty_desc">{t(L, 'sortQty')}</option>
        </select>
      </div>

      <div className="count-line">{data?.products.length ?? 0} {t(L, 'products')}</div>

      {groups.map(([group, items]) => (
        <section key={group}>
          <h2 className="group-title">{group}</h2>
          <div className="cards">
            {items.map(p => <ProductCard key={p.id} p={p} ui={ui} onOpen={() => setSelected(p)} />)}
          </div>
        </section>
      ))}
      {data && data.products.length === 0 && <p style={{ color: 'var(--muted)' }}>{t(L, 'noProductsMatch')}</p>}

      {quote.length > 0 && (
        <div className="quote-bar">
          <span>{quote.length} {t(L, 'itemsInQuote')} {t(L, 'quote')}</span>
          <button className="btn" onClick={() => setShowQuote(true)}>{t(L, 'quote')}</button>
        </div>
      )}

      {selected && (
        <ProductDetail p={selected} ui={ui} onClose={() => setSelected(null)}
          onRecorded={() => { setSelected(null); load(); }}
          onAddQuote={line => { setQuote([...quote, line]); setSelected(null); }} />
      )}
      {showQuote && (
        <QuoteDrawer ui={ui} lines={quote} setLines={setQuote} onClose={() => setShowQuote(false)} />
      )}
      {showCustomQuote && (
        <div className="cq-overlay">
          <div className="cq-page">
            <button className="icon-btn cq-back" onClick={() => setShowCustomQuote(false)}>
              {L === 'ar' ? '→' : '←'} {t(L, 'backToCatalogue')}
            </button>
            {error && <div className="error">{error}</div>}
            {ok && <div className="ok-msg">{ok}</div>}
            <CustomQuoteForm L={L} endpoint="/api/sales/custom-quote/pdf"
              onError={setError} onOk={setOk} />
          </div>
        </div>
      )}
      {getRole() === 'Sales' && <p style={{ color: 'var(--muted)', fontSize: 13 }}></p>}
    </div>
  );
}

function ProductCard({ p, ui, onOpen }: { p: Product; ui: UiState; onOpen: () => void }) {
  const L = ui.lang;
  const skuLine = [p.sku, p.size, p.brand].filter(Boolean).join(' · ');
  return (
    <button className="card" onClick={onOpen}>
      {p.imageUrl ? <img src={p.imageUrl} alt="" loading="lazy" />
        : <span className="no-img">{t(L, 'noPhoto')}</span>}
      <span style={{ flex: 1, minWidth: 0 }}>
        <h3>{p.nameFull} {p.onSale && <span className="sale-tag">🏷 {t(L, 'sale')}</span>}</h3>
        <div className="sku-line">{skuLine}</div>
        <span className={`badge ${p.availability}`}>
          {p.availability === 'available' ? t(L, 'available')
            : p.availability === 'out_of_stock' ? t(L, 'outOfStock') : t(L, 'toConfirm')}
        </span>
        <span className="qty-chips">
          <span className="qty-chip">{t(L, 'company')}<b>{p.qtyCompany}</b></span>
          <span className="qty-chip">{t(L, 'warehouse')}<b>{p.qtyWarehouse}</b></span>
          <span className="qty-chip">{t(L, 'sahab')}<b>{p.qtySahab}</b></span>
        </span>
        <span className="price-boxes">
          <span className="price-box"><small>{t(L, 'beforeTax')}</small><b>{money(p.priceExTax)}</b></span>
          <span className="price-box"><small>{t(L, 'afterTax')}</small><b>{money(p.priceIncl)}</b></span>
        </span>
        <span className="lowest" style={{ display: 'block' }}>
          <span className="shield">🛡</span> {t(L, 'lowest')}{p.minimumSet ? '' : ` ${t(L, 'noMinimum')}`}:{' '}
          <b>{p.lowestPrice != null ? `${money(p.lowestPrice)} JOD` : t(L, 'priceToConfirm')}</b>
        </span>
      </span>
    </button>
  );
}

function ProductDetail({ p, ui, onClose, onRecorded, onAddQuote }: {
  p: Product; ui: UiState; onClose: () => void; onRecorded: () => void;
  onAddQuote: (line: QuoteLine) => void;
}) {
  const L = ui.lang;
  const [copied, setCopied] = useState(false);
  const [error, setError] = useState('');
  const [ok, setOk] = useState('');
  const [loc, setLoc] = useState('Company');
  const [qty, setQty] = useState(1);
  const [unit, setUnit] = useState(p.lowestPrice ?? p.priceIncl ?? 0);
  const [discount, setDiscount] = useState(p.discountPct);
  const [config, setConfig] = useState<Configurator | null>(null);
  const [depId, setDepId] = useState<string>('');
  const [modSel, setModSel] = useState<Record<string, number>>({});
  const [configResult, setConfigResult] = useState<ConfigureResult | null>(null);
  const isIot = p.section.startsWith('IoT');

  useEffect(() => {
    if (isIot) api<Configurator>(`/api/catalog/${p.id}/configurator`).then(setConfig).catch(() => {});
  }, [p.id, isIot]);

  async function runConfigure() {
    setError('');
    try {
      const r = await api<ConfigureResult>(`/api/catalog/${p.id}/configure`, {
        method: 'POST',
        body: JSON.stringify({
          deploymentId: depId || null,
          modules: Object.entries(modSel).filter(([, n]) => n > 0)
            .map(([moduleId, units]) => ({ moduleId, units }))
        })
      });
      setConfigResult(r);
    } catch (e) { setError((e as Error).message); }
  }

  async function recordSale() {
    setError(''); setOk('');
    try {
      await api('/api/sales/record', {
        method: 'POST',
        body: JSON.stringify({
          productId: p.id, location: loc, quantity: qty, unitPriceIncl: unit,
          discountPct: discount, configurationJson: configResult?.configurationJson ?? null
        })
      });
      setOk(t(L, 'saleRecorded'));
      setTimeout(onRecorded, 700);
    } catch (e) { setError((e as Error).message); }
  }

  const link = `${window.location.origin}/?product=${encodeURIComponent(p.sku)}`;
  return (
    <div className="overlay" onClick={onClose}>
      <div className="modal" onClick={e => e.stopPropagation()}>
        <div style={{ display: 'flex', gap: 16 }}>
          {p.imageUrl && <img src={p.imageUrl} alt="" style={{ width: 120, height: 120, objectFit: 'contain' }} />}
          <div>
            <h2>{p.nameFull}</h2>
            <div className="sku-line">{t(L, 'category')}: {p.section} / {p.subGroup}</div>
            <div className="sku-line">SKU: {p.sku}{p.barcode ? ` · ${t(L, 'barcode')}: ${p.barcode}` : ''}{p.size ? ` · ${p.size}` : ''}</div>
            <span className={`badge ${p.availability}`}>{p.availability === 'available' ? t(L, 'available') : t(L, 'toConfirm')}</span>
            <div className="qty-chips">
              <span className="qty-chip">{t(L, 'company')}<b>{p.qtyCompany}</b></span>
              <span className="qty-chip">{t(L, 'warehouse')}<b>{p.qtyWarehouse}</b></span>
              <span className="qty-chip">{t(L, 'sahab')}<b>{p.qtySahab}</b></span>
            </div>
            <div className="lowest"><span className="shield">🛡</span> {t(L, 'lowest')}
              {p.minimumSet ? '' : ` ${t(L, 'noMinimum')}`}: <b>{p.lowestPrice != null ? `${money(p.lowestPrice)} JOD` : t(L, 'priceToConfirm')}</b></div>
          </div>
        </div>
        {p.description && <>
          <h3>{t(L, 'specifications')}</h3>
          <div className="specs">{L === 'ar' && p.descriptionAr ? p.descriptionAr : p.description}</div>
        </>}
        {p.noteForSales && <p>{p.noteForSales}</p>}
        {error && <div className="error">{error}</div>}
        {ok && <div className="ok-msg">{ok}</div>}

        {isIot && config && (
          <div>
            <h3>{t(L, 'configure')}</h3>
            {config.deployments.length === 0 && config.modules.length === 0 &&
              <p style={{ color: 'var(--muted)' }}>{t(L, 'priceToConfirm')} — {t(L, 'pricingNotActivated')}
                {config.legacyPriceIncl != null && <> {t(L, 'listPrice')}: {money(config.legacyPriceIncl)} JOD.</>}</p>}
            {config.deployments.length > 0 && <>
              <label>{t(L, 'deployment')}</label>
              <select value={depId} onChange={e => setDepId(e.target.value)} style={{ width: '100%' }}>
                <option value="">—</option>
                {config.deployments.map(d => (
                  <option key={d.id} value={d.id}>
                    {L === 'ar' && d.nameAr ? d.nameAr : d.nameEn}
                    {d.oneTimePrice != null ? ` · ${money(d.oneTimePrice)} ${t(L, 'oneTime')}` : ''}
                    {d.monthlyPrice != null ? ` · ${money(d.monthlyPrice)}/${t(L, 'monthly')}` : ''}
                    {d.yearlyPrice != null ? ` · ${money(d.yearlyPrice)}/${t(L, 'yearly')}` : ''}
                    {d.oneTimePrice == null && d.monthlyPrice == null && d.yearlyPrice == null ? ` · ${t(L, 'priceToConfirm')}` : ''}
                  </option>
                ))}
              </select>
            </>}
            {config.modules.length > 0 && <>
              <h4>{t(L, 'modules')}</h4>
              {config.modules.map(m => (
                <label key={m.id} style={{ display: 'flex', gap: 8, alignItems: 'center', margin: '6px 0' }}>
                  <input type="checkbox" disabled={m.pricingType !== 'optional'}
                    checked={m.pricingType !== 'optional' || (modSel[m.id] ?? 0) > 0}
                    onChange={e => setModSel({ ...modSel, [m.id]: e.target.checked ? 1 : 0 })} />
                  <span style={{ flex: 1 }}>{L === 'ar' && m.nameAr ? m.nameAr : m.nameEn}
                    {m.pricingType === 'included' ? ` (${t(L, 'included')})` : ''}
                    {m.oneTimePrice != null ? ` · ${money(m.oneTimePrice)}` : ''}
                    {m.monthlyPrice != null ? ` · ${money(m.monthlyPrice)}/${t(L, 'perMonthShort')}` : ''}
                    {m.yearlyPrice != null ? ` · ${money(m.yearlyPrice)}/${t(L, 'perYearShort')}` : ''}
                    {m.pricingType !== 'included' && m.oneTimePrice == null && m.monthlyPrice == null && m.yearlyPrice == null
                      ? ` · ${t(L, 'priceToConfirm')}` : ''}
                  </span>
                  {m.pricingUnit !== 'flat' && (modSel[m.id] ?? 0) > 0 && (
                    <input type="number" min={1} value={modSel[m.id]} style={{ width: 80 }}
                      onChange={e => setModSel({ ...modSel, [m.id]: Number(e.target.value) })} />
                  )}
                </label>
              ))}
            </>}
            {(config.deployments.length > 0 || config.modules.length > 0) &&
              <button className="btn secondary" onClick={runConfigure}>{t(L, 'configure')}</button>}
            {configResult && (
              <div className="specs" style={{ marginTop: 12 }}>
                {configResult.summary}<br />
                {configResult.priceToConfirm ? <b>{t(L, 'priceToConfirm')}</b> : <>
                  {t(L, 'oneTime')}: <b>{money(configResult.oneTime)} JOD</b> ·{' '}
                  {t(L, 'monthly')}: <b>{money(configResult.monthly)} JOD</b> ·{' '}
                  {t(L, 'yearly')}: <b>{money(configResult.yearly)} JOD</b></>}
              </div>
            )}
          </div>
        )}

        <div className="form-grid">
          <div><label>{t(L, 'location')}</label>
            <select value={loc} onChange={e => setLoc(e.target.value)}>
              <option value="Company">{t(L, 'company')}</option>
              <option value="Warehouse">{t(L, 'warehouse')}</option>
              <option value="Sahab">{t(L, 'sahab')}</option>
            </select></div>
          <div><label>{t(L, 'quantity')}</label>
            <input type="number" min={1} value={qty} onChange={e => setQty(Number(e.target.value))} /></div>
          <div><label>{t(L, 'unitPrice')}</label>
            <input type="number" step="0.01" min={0} value={unit} onChange={e => setUnit(Number(e.target.value))} /></div>
          <div><label>{t(L, 'discount')}</label>
            <input type="number" step="0.1" min={0} max={10} value={discount} onChange={e => setDiscount(Number(e.target.value))} /></div>
        </div>

        <div className="row">
          <button className="btn" onClick={recordSale}>{t(L, 'recordSale')}</button>
          <button className="btn secondary" onClick={() => onAddQuote({
            product: p, quantity: qty, unitPriceIncl: unit, discountPct: discount,
            configurationJson: configResult?.configurationJson,
            configOneTime: configResult?.oneTime, configMonthly: configResult?.monthly,
            configYearly: configResult?.yearly, summary: configResult?.summary
          })}>{t(L, 'addToQuote')}</button>
          <button className="btn secondary" onClick={async () => {
            await navigator.clipboard.writeText(`${p.sku} — ${link}`); setCopied(true);
          }}>{copied ? t(L, 'copied') : t(L, 'copyLink')}</button>
          <button className="btn secondary" onClick={onClose}>{t(L, 'close')}</button>
        </div>
      </div>
    </div>
  );
}

function QuoteDrawer({ ui, lines, setLines, onClose }: {
  ui: UiState; lines: QuoteLine[]; setLines: (l: QuoteLine[]) => void; onClose: () => void;
}) {
  const L = ui.lang;
  const [customer, setCustomer] = useState('');
  const [phone, setPhone] = useState('');
  const [company, setCompany] = useState('');
  const [validity, setValidity] = useState(7);
  const [error, setError] = useState('');
  const [created, setCreated] = useState<any>(null);

  async function create() {
    setError('');
    try {
      const q = await api<any>('/api/sales/quotes', {
        method: 'POST',
        body: JSON.stringify({
          customerName: customer, customerPhone: phone, customerCompany: company,
          validityDays: validity,
          lines: lines.map(l => ({
            productId: l.product.id, quantity: l.quantity, unitPriceIncl: l.unitPriceIncl,
            discountPct: l.discountPct, configurationJson: l.configurationJson,
            configOneTime: l.configOneTime, configMonthly: l.configMonthly, configYearly: l.configYearly
          }))
        })
      });
      setCreated(q); setLines([]);
    } catch (e) { setError((e as Error).message); }
  }

  const total = lines.reduce((s, l) => s + l.unitPriceIncl * l.quantity, 0);
  return (
    <div className="overlay" onClick={onClose}>
      <div className="modal" onClick={e => e.stopPropagation()}>
        <h2>{t(L, 'quote')}</h2>
        {error && <div className="error">{error}</div>}
        {created ? (
          <div>
            <div className="ok-msg">{t(L, 'quote')} {created.quoteNumber} {t(L, 'quoteCreated')}</div>
            <div className="specs">
              {created.customerName}<br />
              {(created.items ?? []).map((i: any) => (
                <div key={i.id}>{i.skuSnapshot} — {i.nameSnapshot} × {i.quantity} @ {money(i.unitPriceIncl)} = {money(i.lineTotalIncl)} JOD</div>
              ))}
              <br />{t(L, 'subtotalExTax')}: {money(created.subtotalExTax)} JOD<br />
              {t(L, 'tax')}: {money(created.taxTotal)} JOD<br />
              <b>{t(L, 'totalInclTax')}: {money(created.totalIncl)} JOD</b><br />
              {created.monthlyTotal > 0 && <>{t(L, 'monthly')}: {money(created.monthlyTotal)} JOD<br /></>}
              {created.yearlyTotal > 0 && <>{t(L, 'yearly')}: {money(created.yearlyTotal)} JOD<br /></>}
              {t(L, 'validFor')} {created.validityDays} {t(L, 'validDays')}
            </div>
            <div className="row">
              <button className="btn" onClick={() => window.print()}>{t(L, 'print')}</button>
              <a className="btn" href={`/api/sales/quotes/${created.id}/pdf?lang=ar`} download>
                PDF عربي</a>
              <a className="btn" href={`/api/sales/quotes/${created.id}/pdf?lang=en`} download>
                PDF English</a>
              <button className="btn secondary" onClick={onClose}>{t(L, 'close')}</button>
            </div>
          </div>
        ) : lines.length === 0 ? <p style={{ color: 'var(--muted)' }}>{t(L, 'quoteEmpty')}</p> : (
          <>
            {lines.map((l, i) => (
              <div key={i} style={{ display: 'flex', gap: 10, alignItems: 'center', margin: '10px 0' }}>
                <span style={{ flex: 1 }}><b>{l.product.sku}</b> {l.summary ?? l.product.nameFull}</span>
                <input type="number" min={1} value={l.quantity} style={{ width: 70 }}
                  onChange={e => { const c = [...lines]; c[i] = { ...c[i], quantity: Number(e.target.value) }; setLines(c); }} />
                <span>{money(l.unitPriceIncl * l.quantity)} JOD</span>
                <button className="icon-btn" onClick={() => setLines(lines.filter((_, j) => j !== i))}>✕</button>
              </div>
            ))}
            <p><b>{t(L, 'totalInclTax')}: {money(total)} JOD</b></p>
            <div className="form-grid">
              <div><label>{t(L, 'customerName')}</label>
                <input value={customer} onChange={e => setCustomer(e.target.value)} /></div>
              <div><label>{t(L, 'phone')}</label><input value={phone} onChange={e => setPhone(e.target.value)} /></div>
              <div><label>{t(L, 'companyName')}</label><input value={company} onChange={e => setCompany(e.target.value)} /></div>
              <div><label>{t(L, 'validityDays')}</label>
                <input type="number" min={1} value={validity} onChange={e => setValidity(Number(e.target.value))} /></div>
            </div>
            <div className="row">
              <button className="btn" onClick={create}>{t(L, 'createQuote')}</button>
              <button className="btn secondary" onClick={onClose}>{t(L, 'close')}</button>
            </div>
          </>
        )}
      </div>
    </div>
  );
}
