import { useEffect, useState } from 'react';
import { api, clearSession, getRole, getToken, setSession } from './api';
import { Lang, t } from './i18n';
import SalesPage from './SalesPage';
import AdminPage from './AdminPage';

export interface UiState { lang: Lang; dark: boolean; toggleLang: () => void; toggleDark: () => void; }

export default function App() {
  const [lang, setLang] = useState<Lang>((localStorage.getItem('nudra_lang') as Lang) || 'en');
  const [dark, setDark] = useState(localStorage.getItem('nudra_dark') === '1');
  const [route, setRoute] = useState(location.pathname);
  const [authed, setAuthed] = useState(!!getToken());

  useEffect(() => {
    document.body.classList.toggle('dark', dark);
    localStorage.setItem('nudra_dark', dark ? '1' : '0');
  }, [dark]);
  useEffect(() => {
    document.documentElement.lang = lang;
    document.documentElement.dir = lang === 'ar' ? 'rtl' : 'ltr';
    localStorage.setItem('nudra_lang', lang);
  }, [lang]);
  useEffect(() => {
    const onPop = () => setRoute(location.pathname);
    addEventListener('popstate', onPop);
    return () => removeEventListener('popstate', onPop);
  }, []);

  const ui: UiState = {
    lang, dark,
    toggleLang: () => setLang(lang === 'en' ? 'ar' : 'en'),
    toggleDark: () => setDark(!dark),
  };
  const go = (path: string) => { history.pushState(null, '', path); setRoute(path); };

  // First page is the sales page directly — no email/password gate.
  // Admin is reached only through the Admin button at the top, which
  // opens the admin login (or first-run admin setup).
  if (route.startsWith('/admin')) {
    if (!authed || getRole() !== 'Admin') {
      return <LoginPage ui={ui} go={go} onDone={() => setAuthed(true)} />;
    }
    return <AdminPage ui={ui} go={go} onLogout={() => { clearSession(); setAuthed(false); go('/'); }} />;
  }
  return <SalesPage ui={ui} go={go} onLogout={() => { clearSession(); setAuthed(false); }} />;
}

function LoginPage({ ui, go, onDone }: { ui: UiState; go: (p: string) => void; onDone: () => void }) {
  const [setup, setSetup] = useState<{ adminExists: boolean; salesExists: boolean } | null>(null);
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [name, setName] = useState('');
  const [error, setError] = useState('');

  useEffect(() => {
    api<{ adminExists: boolean; salesExists: boolean }>('/api/auth/setup-status')
      .then(setSetup).catch(() => setSetup({ adminExists: true, salesExists: true }));
  }, []);

  const firstRun = setup !== null && !setup.adminExists;

  async function submit(e: React.FormEvent) {
    e.preventDefault(); setError('');
    try {
      const r = firstRun
        ? await api<{ token: string; role: string }>('/api/auth/setup-admin', {
            method: 'POST', body: JSON.stringify({ email, password, displayName: name || 'Admin' }) })
        : await api<{ token: string; role: string }>('/api/auth/login', {
            method: 'POST', body: JSON.stringify({ email, password }) });
      if (r.role !== 'Admin') { setError(t(ui.lang, 'notAdminAccount')); return; }
      setSession(r.token, r.role);
      onDone();
    } catch (err) { setError((err as Error).message); }
  }

  return (
    <div className="login-wrap">
      <form className="login-card" onSubmit={submit}>
        <div className="brand"><span className="logo">NUDRA</span></div>
        <h1>{firstRun ? t(ui.lang, 'createAdminAccount') : t(ui.lang, 'salesStock')}</h1>
        <p style={{ color: 'var(--muted)', margin: 0 }}>
          {firstRun ? t(ui.lang, 'firstRunNote') : t(ui.lang, 'adminLoginOnly')}
        </p>
        {error && <div className="error">{error}</div>}
        {firstRun && <>
          <label>{t(ui.lang, 'displayName')}</label>
          <input value={name} onChange={e => setName(e.target.value)} placeholder={t(ui.lang, 'superAdmin')} />
        </>}
        <label>{t(ui.lang, 'email')}</label>
        <input type="email" required value={email} onChange={e => setEmail(e.target.value)} autoComplete="username" />
        <label>{t(ui.lang, 'password')}</label>
        <input type="password" required value={password} onChange={e => setPassword(e.target.value)}
          autoComplete={firstRun ? 'new-password' : 'current-password'} />
        <div style={{ marginTop: 20 }}>
          <button className="btn w-full" type="submit">{firstRun ? t(ui.lang, 'createAdmin') : t(ui.lang, 'login')}</button>
        </div>
        <div className="row" style={{ display: 'flex', gap: 8, marginTop: 14 }}>
          <button type="button" className="icon-btn" onClick={ui.toggleLang}>{ui.lang === 'en' ? 'العربية' : 'English'}</button>
          <button type="button" className="icon-btn" onClick={ui.toggleDark}>{ui.dark ? '☀' : '☾'}</button>
          <button type="button" className="icon-btn" onClick={() => go('/')}>← {t(ui.lang, 'sales')}</button>
        </div>
      </form>
    </div>
  );
}
