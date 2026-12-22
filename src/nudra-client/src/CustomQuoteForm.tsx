import { useState } from 'react';
import { getToken, money } from './api';
import { Lang, t } from './i18n';

interface CustomItem {
  name: string; model: string; specifications: string;
  imageBase64: string; quantity: number; unitPrice: number;
}
const blankItem = (): CustomItem => ({ name: '', model: '', specifications: '', imageBase64: '', quantity: 1, unitPrice: 0 });
const NOTES_AR = [
  'العرض شامل التوريد.',
  'الأسعار بالدينار الأردني وشاملة الضريبة العامة للمبيعات.',
  'مدة التوريد: أسبوع واحد من تاريخ التبليغ بقرار الإحالة.',
  'تلتزم الشركة بتقديم كفالة عدلية (سوء مصنعية).',
].join('\n');
const NOTES_EN = [
  'The offer includes supply.',
  'Prices are in Jordanian Dinars and include the general sales tax.',
  'Delivery period: one week from the award notification date.',
  'The company undertakes to provide a judicial guarantee (manufacturing defects).',
].join('\n');

export default function CustomQuoteForm({ L, endpoint, onError, onOk }:
  { L: Lang; endpoint: string; onError: (m: string) => void; onOk: (m: string) => void }) {
  const [title, setTitle] = useState('Technical & Financial Proposal for POS Hardware');
  const [heading, setHeading] = useState(L === 'ar' ? 'عرض سعر – ' : 'Price Quote – ');
  const [proposedTo, setProposedTo] = useState('');
  const [preparedBy, setPreparedBy] = useState('');
  const [email, setEmail] = useState('sales@example.com');
  const [phone, setPhone] = useState('+962 7 0000 0000');
  const [date, setDate] = useState(() => {
    const d = new Date();
    return `${String(d.getDate()).padStart(2, '0')}/${String(d.getMonth() + 1).padStart(2, '0')}/${d.getFullYear()}`;
  });
  const [items, setItems] = useState<CustomItem[]>([blankItem()]);
  const [notes, setNotes] = useState(L === 'ar' ? NOTES_AR : NOTES_EN);
  const [busy, setBusy] = useState('');

  const grand = items.reduce((s, i) => s + i.quantity * i.unitPrice, 0);
  const setItem = (idx: number, patch: Partial<CustomItem>) =>
    setItems(items.map((it, i) => i === idx ? { ...it, ...patch } : it));

  function pickImage(idx: number, file: File | null) {
    if (!file) return;
    if (file.size > 5_000_000) { onError('Image is too large (max 5 MB).'); return; }
    const reader = new FileReader();
    reader.onload = () => setItem(idx, { imageBase64: String(reader.result) });
    reader.readAsDataURL(file);
  }

  async function download(lang: 'ar' | 'en') {
    onError(''); setBusy(lang);
    try {
      const resp = await fetch(`${endpoint}?lang=${lang}`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json',
          ...(getToken() ? { Authorization: `Bearer ${getToken()}` } : {}) },
        body: JSON.stringify({
          title, sectionHeading: heading, proposedTo, preparedBy, email, phone, date,
          items, notes: lang === 'en' && notes === NOTES_AR ? NOTES_EN
            : lang === 'ar' && notes === NOTES_EN ? NOTES_AR : notes,
        }),
      });
      if (!resp.ok) {
        let msg = `Request failed (${resp.status})`;
        try { const j = await resp.json(); if (j.error) msg = j.error; } catch { /* keep */ }
        throw new Error(msg);
      }
      const blob = await resp.blob();
      const a = document.createElement('a');
      a.href = URL.createObjectURL(blob);
      a.download = `custom-quote-${lang}.pdf`;
      a.click();
      URL.revokeObjectURL(a.href);
      onOk(lang === 'ar' ? 'تم تنزيل عرض السعر PDF.' : 'Quote PDF downloaded.');
    } catch (e) { onError((e as Error).message); }
    finally { setBusy(''); }
  }

  return (
    <div className="cq">
      <h2 className="cq-title">✎ {t(L, 'customQuote')}</h2>
      <p className="cq-body">{t(L, 'customQuoteBody')}</p>

      <section className="cq-section">
        <h3 className="cq-section-title">{t(L, 'basicInfo')}</h3>
        <div className="cq-field">
          <label>{t(L, 'docTitle')}</label>
          <input dir="auto" value={title} onChange={e => setTitle(e.target.value)} />
        </div>
        <div className="cq-field">
          <label>{t(L, 'sectionHeading')}</label>
          <input dir="auto" value={heading} onChange={e => setHeading(e.target.value)} />
        </div>
        <div className="cq-grid cq-grid-2">
          <div className="cq-field">
            <label>{t(L, 'proposedTo')}</label>
            <input value={proposedTo} onChange={e => setProposedTo(e.target.value)} />
          </div>
          <div className="cq-field">
            <label>{t(L, 'preparedBy')}</label>
            <input value={preparedBy} onChange={e => setPreparedBy(e.target.value)} />
          </div>
        </div>
        <div className="cq-grid cq-grid-3">
          <div className="cq-field">
            <label>{t(L, 'email')}</label>
            <input type="email" dir="ltr" value={email} onChange={e => setEmail(e.target.value)} />
          </div>
          <div className="cq-field">
            <label>{t(L, 'contactPhone')}</label>
            <input dir="ltr" value={phone} onChange={e => setPhone(e.target.value)} />
          </div>
          <div className="cq-field">
            <label>{t(L, 'quoteDate')}</label>
            <input dir="ltr" value={date} onChange={e => setDate(e.target.value)} />
          </div>
        </div>
      </section>

      <section className="cq-section">
        <h3 className="cq-section-title">{t(L, 'quoteItems')}</h3>
        {items.map((item, idx) => (
          <div key={idx} className="cq-item">
            <div className="cq-item-head">
              <b>#{idx + 1}</b>
              {items.length > 1 && (
                <button type="button" className="cq-remove"
                  onClick={() => setItems(items.filter((_, i) => i !== idx))}>
                  ✕ {t(L, 'removeItem')}</button>)}
            </div>
            <div className="cq-grid cq-name-model">
              <div className="cq-field">
                <label>{t(L, 'itemName')}</label>
                <input dir="auto" value={item.name} onChange={e => setItem(idx, { name: e.target.value })} />
              </div>
              <div className="cq-field">
                <label>{t(L, 'itemModel')}</label>
                <input dir="auto" value={item.model} onChange={e => setItem(idx, { model: e.target.value })} />
              </div>
            </div>
            <div className="cq-field">
              <label>{t(L, 'itemSpecs')}</label>
              <textarea className="cq-textarea" value={item.specifications}
                onChange={e => setItem(idx, { specifications: e.target.value })} />
            </div>
            <div className="cq-grid cq-item-row">
              <div className="cq-field">
                <label>{t(L, 'itemImage')}</label>
                <div className="cq-image">
                  <label className="cq-upload">
                    📷 {t(L, 'chooseImage')}
                    <input type="file" accept="image/jpeg,image/png,image/webp,image/gif"
                      onChange={e => pickImage(idx, e.target.files?.[0] ?? null)} />
                  </label>
                  {item.imageBase64 && (
                    <>
                      <img src={item.imageBase64} alt="" className="cq-thumb" />
                      <button type="button" className="cq-remove"
                        onClick={() => setItem(idx, { imageBase64: '' })}>
                        ✕ {t(L, 'removeImage')}</button>
                    </>)}
                </div>
              </div>
              <div className="cq-field">
                <label>{t(L, 'quantity')}</label>
                <input type="number" min={1} value={item.quantity}
                  onChange={e => setItem(idx, { quantity: Math.max(1, Number(e.target.value) || 1) })} />
              </div>
              <div className="cq-field">
                <label>{t(L, 'unitPriceJod')}</label>
                <input type="number" min={0} step="0.01" value={item.unitPrice}
                  onChange={e => setItem(idx, { unitPrice: Math.max(0, Number(e.target.value) || 0) })} />
              </div>
              <div className="cq-field">
                <label>{t(L, 'lineTotal')}</label>
                <input readOnly className="cq-readonly" value={money(item.quantity * item.unitPrice)} />
              </div>
            </div>
          </div>
        ))}
        <button type="button" className="cq-add"
          onClick={() => setItems([...items, blankItem()])}>{t(L, 'addItem')}</button>
      </section>

      <section className="cq-section">
        <h3 className="cq-section-title">{t(L, 'notesSection')}</h3>
        <div className="cq-field">
          <label>{t(L, 'notesLabel')}</label>
          <textarea className="cq-textarea" value={notes} onChange={e => setNotes(e.target.value)} />
        </div>
      </section>

      <div className="cq-footer">
        <div className="cq-grand">
          {t(L, 'grandTotal')}: <b>{money(grand)} {L === 'ar' ? 'دينار' : 'JOD'}</b>
        </div>
        <div className="cq-actions">
          <button type="button" className="btn" disabled={!!busy} onClick={() => download('ar')}>
            {busy === 'ar' ? t(L, 'generating') : 'PDF عربي'}</button>
          <button type="button" className="btn" disabled={!!busy} onClick={() => download('en')}>
            {busy === 'en' ? t(L, 'generating') : 'PDF English'}</button>
        </div>
      </div>
    </div>
  );
}
