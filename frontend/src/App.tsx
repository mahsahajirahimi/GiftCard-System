import { useEffect, useMemo, useRef, useState } from 'react';
import type { FormEvent, ReactNode } from 'react';
import {
  ArrowDownRight, ArrowRight, ArrowUpRight, BadgeCheck, Check, CheckCircle2,
  ChevronLeft, ChevronRight, CircleAlert, Clock3, Copy, CreditCard, Eye, Gift,
  Heart, LockKeyhole, LogOut, Minus, Moon, Plus, RefreshCw, Search,
  ShieldCheck, ShoppingBag, Sparkles, Star, Sun, Ticket, Trash2, WandSparkles,
  X, Zap,
} from 'lucide-react';
import { api } from './api';
import type {
  AccessToken, CartItem, CatalogProduct, GiftCard, LoyaltyBalance, LoyaltyHistoryPage,
  OrderDetails, Overlay, Page, PaymentDetails, ProductCategory, RevealedGiftCard,
  ShoppingCart, User,
} from './types';
import { categoryOf, money, prettyNumber, previewProducts } from './types';

const STORE = {
  token: 'puffi.auth', order: 'puffi.order', payment: 'puffi.payment', paymentKey: 'puffi.payment-key', theme: 'puffi.theme',
} as const;
const PALETTES = ['lilac', 'peach', 'berry', 'mint', 'sky', 'butter'] as const;
type Palette = typeof PALETTES[number];
const displayDate = (iso: string | null | undefined) => iso
  ? new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric', year: 'numeric' }).format(new Date(iso))
  : 'Date unavailable';

function readSession<T>(key: string): T | null {
  try { const value = sessionStorage.getItem(key); return value ? JSON.parse(value) as T : null; }
  catch { return null; }
}
function persist<T>(key: string, value: T | null) {
  if (value === null) sessionStorage.removeItem(key);
  else sessionStorage.setItem(key, JSON.stringify(value));
}
function paletteFor(name: string): Palette {
  let value = 0;
  for (const char of name) value += char.charCodeAt(0);
  return PALETTES[value % PALETTES.length];
}
const CUSTOM_GIFT_ART: Record<string, string> = {
  'moonlight gaming': 'moonlight-gaming',
  'the little treat': 'the-little-treat',
  'cloud nine studio': 'cloud-nine-studio',
  'cozy coffee': 'cozy-coffee',
  'play more pass': 'play-more-pass',
  'sweet shopping': 'sweet-shopping',
  'lavender dream': 'lavender-dream',
  'peachy love': 'peachy-love',
  'minty wish': 'minty-wish',
  'golden glow': 'golden-glow',
  'cherry pop': 'cherry-pop',
  'bunny bloom': 'bunny-bloom',
};
function giftArtFor(name: string): string | undefined {
  return CUSTOM_GIFT_ART[name.trim().toLowerCase().replace(/\s+/g, ' ')];
}
function giftThemeFor(name: string): string {
  const art = giftArtFor(name);
  return art ? `gift-theme-${art}` : '';
}
function puffyCategory(name: string) {
  const category = categoryOf(name);
  return category === 'gaming' ? 'PLAY TIME' : category === 'shopping' ? 'LITTLE LUXURIES' : 'SOMETHING LOVELY';
}

function PuffiMark({ small = false }: { small?: boolean }) {
  return (
    <span className={`puffi-mark${small ? ' tiny' : ''}`} aria-hidden="true">
      <svg viewBox="0 0 64 64" fill="none">
        <path d="M16 25c-7-8 7-17 16-8 9-9 23 0 16 8 12 7 3 21-7 21-4 9-14 9-18 0-10 0-19-14-7-21Z" fill="url(#puffi-grad)" />
        <circle cx="25" cy="34" r="2.35" fill="#44315C"/><circle cx="39" cy="34" r="2.35" fill="#44315C"/>
        <path d="M29 40q3 3.8 6 0" stroke="#44315C" strokeWidth="2.3" strokeLinecap="round"/>
        <ellipse cx="20" cy="39" rx="4.2" ry="2.6" fill="#FDE0E8" opacity=".8"/>
        <ellipse cx="44" cy="39" rx="4.2" ry="2.6" fill="#FDE0E8" opacity=".8"/>
        <path d="m49 10 2.3 4.2L55.5 16l-4.2 2.3L49 22.5l-2.3-4.2-4.2-2.3 4.2-1.8Z" fill="#FFF"/>
        <defs><linearGradient id="puffi-grad" x1="7" y1="16" x2="53" y2="50" gradientUnits="userSpaceOnUse"><stop stopColor="#FFA4CE"/><stop offset="1" stopColor="#A894FC"/></linearGradient></defs>
      </svg>
    </span>
  );
}
function Brand() {
  return <span className="brand-lockup"><PuffiMark/><span className="brand-word">puffi<span>.</span></span></span>;
}
function SparkleDecor({ className = '' }: { className?: string }) {
  return <span aria-hidden="true" className={`sparkle-decor ${className}`}>✦</span>;
}
function GiftVisual({ name, price, palette, hero = false }: {
  name: string; price?: number; palette: Palette; hero?: boolean;
}) {
  const artwork = giftArtFor(name);
  return (
    <div className={`visual-card palette-${palette}${artwork ? ` gift-themed gift-theme-${artwork}` : ''}${hero ? ' hero-card' : ''}`} aria-hidden="true">
      <div className="visual-card-sheen"/>
      {artwork && <img className="visual-art" src={`/cards/${artwork}.svg`} alt="" decoding="async" loading="lazy" draggable={false}/>}
      <div className="visual-card-top"><span className="visual-mini-brand"><span className="mini-spark">✳</span> puffi.</span><span className="visual-stars">✦ ✧</span></div>
      <div className="visual-center">
        {!artwork && <span className="visual-glyph">{categoryOf(name) === 'gaming' ? '✳' : categoryOf(name) === 'shopping' ? '♡' : '✿'}</span>}
        <strong>{name}</strong>
      </div>
      <div className="visual-card-bottom"><span>A LITTLE SOMETHING FOR YOU</span><strong>{price !== undefined ? money(price) : 'JUST FOR YOU ♡'}</strong></div>
      <div className="glass-edge-flare"/>
    </div>
  );
}
function ViewHeader({ label, title, highlight, description, aside }: {
  label: string; title: string; highlight: string; description: string; aside?: ReactNode;
}) {
  return <div className="view-heading"><div><div className="eyebrow lavender"><Sparkles size={14}/>{label}</div><h1>{title} <em>{highlight}</em></h1><p>{description}</p></div>{aside}</div>;
}
function EmptyState({ icon, title, description, children }: {
  icon: ReactNode; title: string; description: string; children?: ReactNode;
}) {
  return <div className="empty-panel glass-panel"><div className="empty-icon">{icon}</div><h3>{title}</h3><p>{description}</p>{children}</div>;
}
function Notice({ children, variant = 'info' }: { children: ReactNode; variant?: 'info' | 'warning' }) {
  return <div className={`notice notice-${variant}`}><CircleAlert size={18}/><span>{children}</span></div>;
}
function ModalShell({ children, onClose, className = '' }: {
  children: ReactNode; onClose: () => void; className?: string;
}) {
  return <div className="modal-backdrop" onMouseDown={(event) => { if (event.target === event.currentTarget) onClose(); }}>
    <div className={`modal glass-panel ${className}`} role="dialog" aria-modal="true" aria-label="Puffi dialog">
      <button className="modal-close icon-plain" type="button" onClick={onClose} aria-label="Close dialog"><X size={20}/></button>{children}
    </div>
  </div>;
}

export default function App() {
  const [theme, setTheme] = useState<'light' | 'dark'>(() => localStorage.getItem(STORE.theme) === 'dark' ? 'dark' : 'light');
  const [page, setPage] = useState<Page>('discover');
  const [overlay, setOverlay] = useState<Overlay>(null);
  const [token, setToken] = useState<string | null>(() => sessionStorage.getItem(STORE.token));
  const [user, setUser] = useState<User | null>(null);
  const [authMode, setAuthMode] = useState<'login' | 'register'>('login');
  const [authBusy, setAuthBusy] = useState(false);
  const [authEmail, setAuthEmail] = useState('');
  const [authPassword, setAuthPassword] = useState('');
  const [products, setProducts] = useState<CatalogProduct[]>([]);
  const [catalogLoading, setCatalogLoading] = useState(true);
  const [catalogError, setCatalogError] = useState<string | null>(null);
  const [search, setSearch] = useState('');
  const [filter, setFilter] = useState<ProductCategory>('all');
  const [cart, setCart] = useState<ShoppingCart | null>(null);
  const [cartBusy, setCartBusy] = useState(false);
  const [pointsToUse, setPointsToUse] = useState(0);
  const [order, setOrder] = useState<OrderDetails | null>(() => readSession<OrderDetails>(STORE.order));
  const [payment, setPayment] = useState<PaymentDetails | null>(() => readSession<PaymentDetails>(STORE.payment));
  const [paymentKey, setPaymentKey] = useState(() => sessionStorage.getItem(STORE.paymentKey) || crypto.randomUUID());
  const [paymentBusy, setPaymentBusy] = useState(false);
  const [cards, setCards] = useState<GiftCard[]>([]);
  const [cardsLoading, setCardsLoading] = useState(false);
  const [cardsError, setCardsError] = useState<string | null>(null);
  const [revealedCard, setRevealedCard] = useState<RevealedGiftCard | null>(null);
  const [revealBusyId, setRevealBusyId] = useState<string | null>(null);
  const [balance, setBalance] = useState<LoyaltyBalance | null>(null);
  const [history, setHistory] = useState<LoyaltyHistoryPage | null>(null);
  const [rewardsLoading, setRewardsLoading] = useState(false);
  const [rewardsError, setRewardsError] = useState<string | null>(null);
  const [historyPage, setHistoryPage] = useState(1);
  const [adminName, setAdminName] = useState('');
  const [adminPrice, setAdminPrice] = useState('25');
  const [adminFace, setAdminFace] = useState('25');
  const [adminBusy, setAdminBusy] = useState(false);
  const [editingProduct, setEditingProduct] = useState<CatalogProduct | null>(null);
  const [editingName, setEditingName] = useState('');
  const [editingPrice, setEditingPrice] = useState('');
  const [toast, setToast] = useState<{ text: string; error: boolean } | null>(null);
  const searchRef = useRef<HTMLInputElement>(null);
  const catalogRef = useRef<HTMLElement>(null);

  function notify(text: string, error = false) { setToast({ text, error }); }
  useEffect(() => { if (!toast) return; const timeout = window.setTimeout(() => setToast(null), 4200); return () => clearTimeout(timeout); }, [toast]);
  useEffect(() => { document.documentElement.dataset.theme = theme; localStorage.setItem(STORE.theme, theme); }, [theme]);
  useEffect(() => {
    const onKey = (event: KeyboardEvent) => { if (event.key === 'Escape') { setOverlay(null); setEditingProduct(null); } };
    document.addEventListener('keydown', onKey);
    document.body.style.overflow = overlay || editingProduct ? 'hidden' : '';
    return () => { document.removeEventListener('keydown', onKey); document.body.style.overflow = ''; };
  }, [overlay, editingProduct]);
  useEffect(() => { void refreshCatalog(); }, []);
  useEffect(() => {
    if (!token) { setUser(null); return; }
    let cancelled = false;
    void api<User>('/auth/me', { token }).then((who) => { if (!cancelled) setUser(who); }).catch(() => {
      if (!cancelled) { sessionStorage.removeItem(STORE.token); setToken(null); setUser(null); }
    });
    return () => { cancelled = true; };
  }, [token]);
  useEffect(() => {
    if (!user || !token || user.role !== 'Customer') return;
    void refreshCart(token);
    void refreshRewards(token, 1);
    void refreshCards(token);
  }, [user, token]);

  async function refreshCatalog() {
    setCatalogLoading(true);
    try { setProducts(await api<CatalogProduct[]>('/catalog/products')); setCatalogError(null); }
    catch (error) { setCatalogError(error instanceof Error ? error.message : 'Catalog unavailable.'); }
    finally { setCatalogLoading(false); }
  }
  async function refreshCart(authToken = token) {
    if (!authToken) return;
    try { setCart(await api<ShoppingCart>('/cart', { token: authToken })); }
    catch (error) { notify(error instanceof Error ? error.message : 'Could not load bag.', true); }
  }
  async function refreshCards(authToken = token) {
    if (!authToken) return;
    setCardsLoading(true);
    try { setCards(await api<GiftCard[]>('/gift-cards', { token: authToken })); setCardsError(null); }
    catch (error) { setCardsError(error instanceof Error ? error.message : 'Could not load cards.'); }
    finally { setCardsLoading(false); }
  }
  async function refreshRewards(authToken = token, requestedPage = historyPage) {
    if (!authToken) return;
    setRewardsLoading(true);
    try {
      const [nextBalance, nextHistory] = await Promise.all([
        api<LoyaltyBalance>('/loyalty/balance', { token: authToken }),
        api<LoyaltyHistoryPage>(`/loyalty/history?page=${requestedPage}&pageSize=6`, { token: authToken }),
      ]);
      setBalance(nextBalance); setHistory(nextHistory); setHistoryPage(requestedPage); setRewardsError(null);
    } catch (error) { setRewardsError(error instanceof Error ? error.message : 'Rewards unavailable.'); }
    finally { setRewardsLoading(false); }
  }
  function logOut() {
    sessionStorage.removeItem(STORE.token);
    Object.values(STORE).filter(key => key !== STORE.theme && key !== STORE.token).forEach(key => sessionStorage.removeItem(key));
    setToken(null); setUser(null); setCart(null); setBalance(null); setHistory(null); setCards([]);
    setOrder(null); setPayment(null); setPage('discover'); setOverlay(null);
    notify('Signed out. See you soon!');
  }
  function requireCustomer() {
    if (!token || !user) { setAuthMode('login'); setOverlay('auth'); return false; }
    if (user.role !== 'Customer') { notify('This space is for customer accounts.', true); return false; }
    return true;
  }
  function go(pageName: Page) {
    if ((pageName === 'collection' || pageName === 'rewards') && !requireCustomer()) return;
    if (pageName === 'studio' && user?.role !== 'Admin') return;
    setOverlay(null); setPage(pageName);
    window.scrollTo({ top: 0, behavior: 'smooth' });
    if (pageName === 'collection') void refreshCards();
    if (pageName === 'rewards') void refreshRewards();
  }
  function browse() { go('discover'); window.setTimeout(() => catalogRef.current?.scrollIntoView({ behavior: 'smooth', block: 'start' }), 50); }
  async function submitAuth(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!authEmail.trim() || !authPassword) { notify('Enter your email and password.', true); return; }
    setAuthBusy(true);
    try {
      if (authMode === 'register') await api('/auth/register', { method: 'POST', body: { email: authEmail.trim(), password: authPassword } });
      const access = await api<AccessToken>('/auth/login', { method: 'POST', body: { email: authEmail.trim(), password: authPassword } });
      sessionStorage.setItem(STORE.token, access.token);
      setToken(access.token);
      setOverlay(null); setAuthPassword('');
      notify(authMode === 'register' ? 'Welcome to Puffi! Your account is ready.' : 'Welcome back, cutie!');
    } catch (error) { notify(error instanceof Error ? error.message : 'Could not sign in.', true); }
    finally { setAuthBusy(false); }
  }
  const cartItems = cart?.items || [];
  const cartCount = cartItems.reduce((sum, item) => sum + item.quantity, 0);
  const cartSubtotal = cartItems.reduce((sum, item) => sum + (products.find(p => p.productId === item.productId)?.priceUsd ?? 0) * item.quantity, 0);
  const maxPoints = Math.min(balance?.availablePoints ?? 0, Math.floor(cartSubtotal * 2));
  const catalog = catalogError ? previewProducts : products.filter((p) => p.isActive);
  const filtered = useMemo(() => catalog.filter(p =>
    (filter === 'all' || categoryOf(p.name) === filter) && p.name.toLowerCase().includes(search.toLowerCase()),
  ), [catalogError, products, filter, search]);
  const isPreview = Boolean(catalogError);

  async function addItem(product: CatalogProduct) {
    if (isPreview) { notify('These are preview cards. Start the API to shop for real.', true); return; }
    if (!requireCustomer() || !token || cartBusy) return;
    setCartBusy(true);
    try {
      const next = await api<ShoppingCart>('/cart/items', {
        token, method: 'POST', body: { productId: product.productId, quantity: 1 },
      });
      setCart(next); notify(`${product.name} is in your bag!`);
    } catch (error) { notify(error instanceof Error ? error.message : 'Could not add to bag.', true); }
    finally { setCartBusy(false); }
  }
  async function changeQuantity(item: CartItem, nextQuantity: number) {
    if (!token || cartBusy) return;
    setCartBusy(true);
    try {
      if (nextQuantity <= 0) {
        await api(`/cart/items/${encodeURIComponent(item.productId)}`, { token, method: 'DELETE' });
        setCart(prev => prev ? { ...prev, items: prev.items.filter(x => x.productId !== item.productId) } : prev);
      } else {
        const next = await api<ShoppingCart>(`/cart/items/${encodeURIComponent(item.productId)}`, {
          token, method: 'PUT', body: { quantity: nextQuantity },
        });
        setCart(next);
      }
    } catch (error) { notify(error instanceof Error ? error.message : 'Could not update bag.', true); }
    finally { setCartBusy(false); }
  }
  async function createCheckout() {
    if (!requireCustomer() || !token || !cartItems.length || cartBusy) return;
    if (!Number.isSafeInteger(pointsToUse) || pointsToUse < 0 || pointsToUse > maxPoints) {
      notify(`Please use 0 to ${maxPoints} reward points.`, true); return;
    }
    setCartBusy(true);
    try {
      const created = await api<OrderDetails>(pointsToUse ? '/cart/checkout/loyalty' : '/cart/checkout', {
        token, method: 'POST', ...(pointsToUse ? { body: { points: pointsToUse } } : {}),
      });
      const nextKey = crypto.randomUUID();
      setOrder(created); setPayment(null); setPaymentKey(nextKey);
      persist(STORE.order, created); persist(STORE.payment, null);
      sessionStorage.setItem(STORE.paymentKey, nextKey);
      setCart({ customerId: user!.userId, items: [] });
      setPointsToUse(0); setOverlay('checkout');
      notify('Order created. One tiny step until the magic happens!');
    } catch (error) { notify(error instanceof Error ? error.message : 'Could not check out.', true); }
    finally { setCartBusy(false); }
  }
  async function pay() {
    if (!token || !order || paymentBusy) return;
    setPaymentBusy(true);
    let key = paymentKey;
    if (payment?.paymentStatus === 'Failed') {
      key = crypto.randomUUID(); setPaymentKey(key); sessionStorage.setItem(STORE.paymentKey, key);
    }
    try {
      const result = await api<PaymentDetails>(`/orders/${order.orderId}/payments`, {
        token, method: 'POST', headers: { 'Idempotency-Key': key },
      });
      applyPayment(result);
      if (result.paymentStatus === 'Succeeded') {
        notify('Payment complete! Your gift cards are ready.');
        void refreshCards(); void refreshRewards();
      } else if (result.paymentStatus === 'Pending') notify('Payment is processing. Check its status shortly.');
      else notify(result.failureReason || 'Payment failed. You can try again.', true);
    } catch (error) {
      notify(error instanceof Error ? error.message : 'Payment could not be completed. Retry with the same key.', true);
    } finally { setPaymentBusy(false); }
  }
  function applyPayment(next: PaymentDetails) {
    setPayment(next); persist(STORE.payment, next);
    setOrder(prev => {
      if (!prev) return prev;
      const updated = { ...prev, status: next.orderStatus };
      persist(STORE.order, updated);
      return updated;
    });
  }
  async function reconcilePayment() {
    if (!token || !order || !payment || paymentBusy) return;
    setPaymentBusy(true);
    try {
      const result = await api<PaymentDetails>(`/orders/${order.orderId}/payments/${payment.paymentId}/reconcile`, {
        token, method: 'POST',
      });
      applyPayment(result);
      if (result.paymentStatus === 'Succeeded') { notify('Confirmed! Your gift is on its way.'); void refreshCards(); void refreshRewards(); }
      else notify('Payment status refreshed.');
    } catch (error) { notify(error instanceof Error ? error.message : 'Could not refresh payment.', true); }
    finally { setPaymentBusy(false); }
  }
  async function cancelOrder() {
    if (!token || !order || paymentBusy) return;
    setPaymentBusy(true);
    try {
      const cancelled = await api<OrderDetails>(`/orders/${order.orderId}/cancel`, { token, method: 'POST' });
      setOrder(cancelled); persist(STORE.order, cancelled);
      setPayment(null); persist(STORE.payment, null);
      notify('Order cancelled. Reserved points will be released soon.');
      void refreshRewards();
    } catch (error) { notify(error instanceof Error ? error.message : 'Could not cancel the order.', true); }
    finally { setPaymentBusy(false); }
  }
  async function reveal(card: GiftCard) {
    if (!token || revealBusyId) return;
    setRevealBusyId(card.id);
    try {
      const result = await api<RevealedGiftCard>(`/gift-cards/${card.id}/reveal`, { token, method: 'POST' });
      setRevealedCard(result); setOverlay('reveal');
      void refreshCards();
    } catch (error) { notify(error instanceof Error ? error.message : 'Could not reveal this card.', true); }
    finally { setRevealBusyId(null); }
  }
  async function copyCode() {
    if (!revealedCard) return;
    try { await navigator.clipboard.writeText(revealedCard.code); notify('Gift card code copied!'); }
    catch { notify('Your browser blocked clipboard access.', true); }
  }
  async function createAdminProduct(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!token) return;
    const price = Number(adminPrice), face = Number(adminFace);
    if (!adminName.trim() || !Number.isFinite(price) || price <= 0 || !Number.isFinite(face) || face <= 0) {
      notify('Enter a valid product name and positive amounts.', true); return;
    }
    setAdminBusy(true);
    try {
      await api('/admin/catalog/products', { method: 'POST', token, body: { name: adminName.trim(), priceUsd: price, faceValueUsd: face } });
      setAdminName(''); setAdminPrice('25'); setAdminFace('25');
      notify('New gift card created!');
      await refreshCatalog();
    } catch (error) { notify(error instanceof Error ? error.message : 'Could not create product.', true); }
    finally { setAdminBusy(false); }
  }
  function startEdit(product: CatalogProduct) { setEditingProduct(product); setEditingName(product.name); setEditingPrice(String(product.priceUsd)); }
  async function saveEdit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!editingProduct || !token || adminBusy) return;
    const price = Number(editingPrice);
    if (!editingName.trim() || !Number.isFinite(price) || price <= 0) { notify('Name and price must be valid.', true); return; }
    setAdminBusy(true);
    try {
      if (editingName.trim() !== editingProduct.name) await api(`/admin/catalog/products/${editingProduct.productId}/name`, {
        token, method: 'PATCH', body: { name: editingName.trim() },
      });
      if (price !== editingProduct.priceUsd) await api(`/admin/catalog/products/${editingProduct.productId}/price`, {
        token, method: 'PATCH', body: { priceUsd: price },
      });
      await refreshCatalog(); setEditingProduct(null); notify('Product updated!');
    } catch (error) { notify(error instanceof Error ? error.message : 'Could not save product.', true); }
    finally { setAdminBusy(false); }
  }
  async function toggleActive(product: CatalogProduct) {
    if (!token || adminBusy) return;
    setAdminBusy(true);
    try {
      await api(`/admin/catalog/products/${product.productId}/status`, {
        token, method: 'PATCH', body: { isActive: !product.isActive },
      });
      await refreshCatalog(); notify(product.isActive ? 'Product paused.' : 'Product activated!');
    } catch (error) { notify(error instanceof Error ? error.message : 'Could not change status.', true); }
    finally { setAdminBusy(false); }
  }

  const successfulPayment = payment?.paymentStatus === 'Succeeded' || order?.status === 'Paid' || order?.status === 'Fulfilled';
  const pendingPayment = payment?.paymentStatus === 'Pending';
  const cancelledOrder = order?.status === 'Cancelled';

  return (
    <div className="puffi-app">
      <div className="scene" aria-hidden="true"><div className="scene-orb orb-one"/><div className="scene-orb orb-two"/><div className="scene-orb orb-three"/><div className="scene-orb orb-four"/><div className="scene-grid"/></div>
      <div className="site-container">
        <header className="site-header glass-panel">
          <button type="button" className="brand-button" onClick={() => go('discover')} aria-label="Puffi home"><Brand/></button>
          <nav className="nav-links" aria-label="Main navigation">
            <button type="button" className={page === 'discover' ? 'nav-active' : ''} onClick={() => go('discover')}>Discover</button>
            <button type="button" className={page === 'collection' ? 'nav-active' : ''} onClick={() => go('collection')}>My gifts</button>
            <button type="button" className={page === 'rewards' ? 'nav-active' : ''} onClick={() => go('rewards')}>Rewards</button>
            {user?.role === 'Admin' && <button type="button" className={page === 'studio' ? 'nav-active' : ''} onClick={() => go('studio')}>Studio</button>}
          </nav>
          <div className="header-actions">
            <button type="button" className="header-icon" aria-label={theme === 'light' ? 'Switch to dark theme' : 'Switch to light theme'} onClick={() => setTheme(theme === 'light' ? 'dark' : 'light')}>
              {theme === 'light' ? <Moon size={18}/> : <Sun size={18}/>}
            </button>
            <button type="button" className="header-bag" onClick={() => requireCustomer() && setOverlay('bag')} aria-label={`Open bag, ${cartCount} items`}><ShoppingBag size={18}/><span className="bag-label">Bag</span><span className="bag-bubble">{cartCount}</span></button>
            {user ? <div className="user-pill"><span className="user-avatar">{user.email.slice(0, 1).toUpperCase()}</span><span className="user-email">{user.email.split('@')[0]}</span><button type="button" onClick={logOut} aria-label="Sign out" title="Sign out"><LogOut size={15}/></button></div>
              : <button type="button" className="sign-in-button" onClick={() => { setAuthMode('login'); setOverlay('auth'); }}>Sign in <ArrowUpRight size={16}/></button>}
          </div>
        </header>

        <main>
          {page === 'discover' && <>
            <section className="hero-layout">
              <div className="hero-copy">
                <div className="eyebrow hero-eyebrow"><span className="eyebrow-dot"/><Sparkles size={14}/> A LITTLE JOY, DELIVERED DIGITALLY</div>
                <h1>Little gifts.<br/><span className="hero-gradient-text">Big happy<span className="hero-period">.</span></span></h1>
                <p className="hero-lede">For the just-because moments, the big celebrations, and everyone who deserves a little <em>something special.</em></p>
                <div className="hero-buttons"><button type="button" className="btn btn-primary" onClick={browse}>Find the perfect gift <ArrowUpRight size={18}/></button><button type="button" className="btn btn-soft" onClick={() => document.getElementById('how-it-works')?.scrollIntoView({ behavior: 'smooth' })}><span className="btn-small-star">✳</span> How it works</button></div>
                <div className="hero-trust"><div className="trust-characters"><span>♡</span><span>✦</span><span>☺</span></div><div><strong>Good vibes included.</strong><small>Thoughtful gifting, minus the guesswork.</small></div></div>
              </div>
              <div className="hero-stage" aria-label="Floating decorative gift cards">
                <div className="stage-halo"/>
                <span className="hero-bubble bubble-one"/><span className="hero-bubble bubble-two"/><span className="hero-bubble bubble-three"/>
                <span className="orbit-ring orbit-ring-one"/><span className="orbit-ring orbit-ring-two"/>
                <div className="stage-card-back"><GiftVisual name="For your favorite person" palette="sky"/></div>
                <div className="stage-card-main"><GiftVisual name="Something lovely" price={50} palette="lilac" hero/></div>
                <div className="stage-float-label float-top glass-panel"><span className="float-icon heart"><Heart size={16} fill="currentColor"/></span><span><b>Sent with love</b><small>always ♡</small></span></div>
                <div className="stage-float-label float-bottom glass-panel"><span className="float-icon gift"><Gift size={18}/></span><span><b>Surprise!</b><small>You've made their day</small></span></div>
                <SparkleDecor className="sparkle-a"/><SparkleDecor className="sparkle-b"/><SparkleDecor className="sparkle-c"/>
                <span className="stage-mascot"><PuffiMark/></span>
              </div>
            </section>

            <div className="feature-ribbon glass-panel" id="how-it-works">
              <div className="ribbon-item"><span className="ribbon-icon ribbon-purple"><Zap size={21}/></span><div><strong>Instant gifting</strong><small>A happy surprise, in a click</small></div></div>
              <span className="ribbon-divider"/>
              <div className="ribbon-item"><span className="ribbon-icon ribbon-pink"><Heart size={21}/></span><div><strong>Picked with love</strong><small>For every kind of favorite</small></div></div>
              <span className="ribbon-divider"/>
              <div className="ribbon-item"><span className="ribbon-icon ribbon-blue"><ShieldCheck size={21}/></span><div><strong>Safe & simple</strong><small>Your gifts, all in one place</small></div></div>
            </div>

            <section ref={catalogRef} className="catalog-section" id="catalog">
              <div className="section-heading"><div><div className="eyebrow lavender"><span>✳</span> THE GOOD STUFF</div><h2>Find their new <em>favorite.</em></h2><p>Something for everyone. Especially the hard-to-shop-for ones.</p></div><div className="section-deco">✿ <span>♡</span></div></div>
              <div className="catalog-toolbar"><div className="filter-tabs" role="group" aria-label="Gift categories">
                {([['all', 'All gifts'], ['gaming', 'Gaming'], ['shopping', 'Shopping'], ['lifestyle', 'Little joys']] as const).map(([key, title]) =>
                  <button type="button" key={key} className={filter === key ? 'selected' : ''} onClick={() => setFilter(key)}>{title}</button>)}
              </div><label className="search-box glass-panel"><Search size={18}/><input ref={searchRef} value={search} onChange={event => setSearch(event.target.value)} placeholder="Search a little joy…" aria-label="Search gift cards"/></label></div>
              {isPreview && <Notice variant="warning">Preview catalog shown because the API is offline. Start your .NET backend to see real products and enable shopping.</Notice>}
              {catalogLoading ? <div className="product-grid">{[1, 2, 3].map(n => <div key={n} className="product-skeleton glass-panel"/>)}</div>
                : filtered.length ? <div className="product-grid">{filtered.map((product, index) => <article className={`product-tile glass-panel ${giftThemeFor(product.name)}`} key={product.productId} style={{ animationDelay: `${index * 55}ms` }}>
                    <div className={`product-illustration${giftArtFor(product.name) ? ' gift-themed' : ''}`}><div className="product-light"/><GiftVisual name={product.name} price={product.faceValueUsd} palette={paletteFor(product.name)}/><span className="product-spark">✦</span></div>
                    <div className="product-meta"><div><span className="product-category">{puffyCategory(product.name)}</span><h3>{product.name}</h3></div><div className="product-bottom"><div className="product-price"><strong>{money(product.priceUsd)}</strong><small>Digital gift card</small></div><button type="button" className="product-add" aria-label={`Add ${product.name} to bag`} title={isPreview ? 'Preview only' : 'Add to bag'} onClick={() => void addItem(product)} disabled={cartBusy}><Plus size={20}/></button></div></div>
                  </article>)}</div>
                : <EmptyState icon={<Search size={28}/>} title="No little treasures found" description="Try another search or choose a different category."><button type="button" className="btn btn-soft" onClick={() => { setFilter('all'); setSearch(''); searchRef.current?.focus(); }}>Clear filters</button></EmptyState>}
            </section>

            <section className="sweet-rewards glass-panel"><div className="reward-orb-one"/><div className="reward-orb-two"/><div className="reward-copy"><div className="eyebrow reward-eyebrow"><Star size={15}/> SOMETHING SWEET FOR YOU</div><h2>Good things come<br/>to those who <em>give.</em></h2><p>Every gift can bring a little joy back to you. Collect reward points, then save them for your next sweet surprise.</p><button type="button" className="btn btn-white" onClick={() => go('rewards')}>Meet your rewards <ArrowUpRight size={18}/></button></div><div className="reward-illustration"><div className="reward-glass-circle circle-far"/><div className="reward-glass-circle circle-mid"/><div className="reward-gel-heart">♥</div><div className="reward-floating-note glass-panel"><Star size={16} fill="currentColor"/> every gift counts</div><span className="reward-star-one">✦</span><span className="reward-star-two">✧</span></div></section>
          </>}

          {page === 'collection' && <section className="inner-page">
            <ViewHeader label="YOUR OWN LITTLE TREASURE TROVE" title="My" highlight="gifts." description="All your lovely surprises, safe and sound in one happy place." aside={<button type="button" className="btn btn-soft" onClick={() => void refreshCards()}><RefreshCw size={17}/> Refresh</button>}/>
            <div className="stat-row"><div className="stat-mini glass-panel"><span><Gift size={18}/></span><small>All gifts</small><strong>{cards.length}</strong></div><div className="stat-mini glass-panel"><span><Eye size={18}/></span><small>Ready to reveal</small><strong>{cards.filter(c => c.status === 'Issued').length}</strong></div><div className="stat-mini glass-panel"><span><BadgeCheck size={18}/></span><small>Active gifts</small><strong>{cards.filter(c => c.status !== 'Expired').length}</strong></div></div>
            {cardsError && <Notice variant="warning">{cardsError}</Notice>}
            {cardsLoading ? <div className="loading-glass glass-panel"><RefreshCw className="spin" size={18}/> Gathering your gifts...</div> : cards.length ?
              <div className="collection-grid">{cards.map((card, index) => <article className="collection-tile glass-panel" key={card.id}><div className="col-visual"><GiftVisual name={`A little gift #${index + 1}`} price={card.faceValueUsd} palette={PALETTES[index % PALETTES.length]}/></div><div className="col-details"><div><span className={`status-chip ${card.status.toLowerCase()}`}>{card.status}</span><h3>{money(card.faceValueUsd)} gift card</h3><p>Issued {displayDate(card.issuedAtUtc)} · Expires {displayDate(card.expiresAtUtc)}</p></div><button type="button" className="btn btn-primary btn-small" onClick={() => void reveal(card)} disabled={card.status === 'Expired' || revealBusyId === card.id}>{revealBusyId === card.id ? 'Revealing…' : card.status === 'Expired' ? 'Expired' : 'Reveal code'} <Eye size={16}/></button></div></article>)}</div>
              : !cardsError && <EmptyState icon={<Gift size={30}/>} title="No presents yet?" description="Your gift cards will appear here after you complete your first purchase."><button type="button" className="btn btn-primary" onClick={browse}>Find a little gift <ArrowRight size={17}/></button></EmptyState>}
          </section>}

          {page === 'rewards' && <section className="inner-page">
            <ViewHeader label="GOOD THINGS COME BACK AROUND" title="Sweet little" highlight="rewards." description="Collect points while you gift. Turn your good taste into even better perks." aside={<button type="button" className="btn btn-soft" onClick={() => void refreshRewards()}><RefreshCw size={17}/> Refresh</button>}/>
            {rewardsError && <Notice variant="warning">{rewardsError} {rewardsError.includes('404') ? 'Check whether Feature 10.8 is running on your API.' : ''}</Notice>}
            <div className="rewards-grid"><div className="balance-panel glass-panel"><div className="balance-shine"/><div className="balance-overline"><span>YOUR AVAILABLE POINTS</span><Sparkles size={21}/></div><div className="balance-large">{balance ? prettyNumber(balance.availablePoints) : '—'}<span>pts</span></div><p>Like little thank-you notes, but you can spend them. ♡</p><div className="balance-stats"><div><span>Reserved</span><strong>{balance ? prettyNumber(balance.reservedPoints) : '—'}</strong></div><div><span>Earned</span><strong>{balance ? prettyNumber(balance.lifetimeEarnedPoints) : '—'}</strong></div><div><span>Redeemed</span><strong>{balance ? prettyNumber(balance.lifetimeRedeemedPoints) : '—'}</strong></div></div><div className="balance-gel">✿</div></div>
              <div className="history-panel glass-panel"><div className="history-head"><div><span className="eyebrow lavender"><Clock3 size={14}/> JUST THE LITTLE DETAILS</span><h3>Point activity</h3></div><span className="history-total">{history ? `${prettyNumber(history.totalCount)} entries` : '—'}</span></div>
                {rewardsLoading ? <div className="history-loading"><RefreshCw className="spin" size={20}/> Loading your points...</div> : history?.items?.length ? <div className="history-list">{history.items.map(entry => <div className="history-entry" key={entry.entryId}><span className={`history-entry-icon ${entry.type.toLowerCase()}`}>{entry.type === 'Earning' ? <Plus size={18}/> : <ArrowDownRight size={18}/>}</span><div><strong>{entry.type === 'Earning' ? 'A little thank you' : 'Points redeemed'}</strong><small>{displayDate(entry.createdAtUtc)} · {entry.status}</small></div><strong className={entry.type === 'Earning' ? 'earned' : 'redeemed'}>{entry.type === 'Earning' ? '+' : '−'}{prettyNumber(entry.points)}</strong></div>)}</div>
                  : <div className="no-history"><Star size={25}/><p>Your reward story starts with a gift.</p></div>}
                <div className="history-footer"><span>Page {history?.page ?? 1} of {history ? Math.max(1, Math.ceil(history.totalCount / history.pageSize)) : 1}</span><div><button type="button" className="page-arrow" aria-label="Previous page" disabled={rewardsLoading || historyPage <= 1} onClick={() => void refreshRewards(token, historyPage - 1)}><ChevronLeft size={17}/></button><button type="button" className="page-arrow" aria-label="Next page" disabled={rewardsLoading || !history || historyPage * history.pageSize >= history.totalCount} onClick={() => void refreshRewards(token, historyPage + 1)}><ChevronRight size={17}/></button></div></div>
              </div></div>
            <div className="rewards-hint glass-panel"><div className="rewards-hint-icon"><Ticket size={21}/></div><div><strong>How does it work?</strong><p>Earn points for successful purchases and use them when checking out. Your server validates the maximum discount and balance.</p></div><button type="button" className="btn btn-soft" onClick={browse}>Browse gifts <ArrowRight size={17}/></button></div>
          </section>}

          {page === 'studio' && user?.role === 'Admin' && <section className="inner-page">
            <ViewHeader label="MADE WITH LOVE, MANAGED BY YOU" title="The little" highlight="studio." description="Create gift cards, update prices, and keep the catalog magical." aside={<button type="button" className="btn btn-soft" onClick={() => void refreshCatalog()}><RefreshCw size={17}/> Refresh</button>}/>
            <div className="studio-grid"><form className="studio-create glass-panel" onSubmit={event => void createAdminProduct(event)}><div className="studio-header"><span className="ribbon-icon ribbon-purple"><WandSparkles size={22}/></span><div><h3>Create a gift card</h3><p>One new reason to smile.</p></div></div><label>Gift card name<input required value={adminName} onChange={e => setAdminName(e.target.value)} placeholder="e.g. Moonlight Gaming"/></label><div className="studio-fields"><label>Price (USD)<input type="number" min="0.01" step="0.01" required value={adminPrice} onChange={e => setAdminPrice(e.target.value)}/></label><label>Face value (USD)<input type="number" min="0.01" step="0.01" required value={adminFace} onChange={e => setAdminFace(e.target.value)}/></label></div><button className="btn btn-primary btn-full" type="submit" disabled={adminBusy}>{adminBusy ? 'Creating…' : 'Create gift card'} <Plus size={17}/></button></form>
              <div className="studio-products glass-panel"><div className="studio-list-header"><h3>All products</h3><span>{products.length} total</span></div>{products.length ? products.map(product => <div className="studio-product" key={product.productId}><span className={`studio-thumb palette-${paletteFor(product.name)}`}>{giftArtFor(product.name) ? <img src={`/cards/${giftArtFor(product.name)}.svg`} alt=""/> : '✦'}</span><div><strong>{product.name}</strong><small>{money(product.priceUsd)} · {product.isActive ? 'Active' : 'Paused'}</small></div><button type="button" onClick={() => startEdit(product)} className="text-action">Edit</button><button disabled={adminBusy} type="button" onClick={() => void toggleActive(product)} className="text-action">{product.isActive ? 'Pause' : 'Activate'}</button></div>) : <div className="studio-empty">Your catalog is waiting for its first product.</div>}</div></div>
          </section>}
        </main>

        <footer className="footer glass-panel"><div className="footer-brand"><Brand/><span>Little gifts, big happy. ♡</span></div><div className="footer-right"><span>Made for all the little moments</span><span className="footer-heart">♥</span><span>© {new Date().getFullYear()} Puffi</span></div></footer>
      </div>

      {overlay === 'bag' && <div className="drawer-backdrop" onMouseDown={event => { if (event.target === event.currentTarget) setOverlay(null); }}>
        <aside className="bag-drawer glass-panel" role="dialog" aria-modal="true" aria-label="Shopping bag"><div className="drawer-heading"><div><div className="eyebrow lavender"><ShoppingBag size={14}/> YOUR LITTLE BAG</div><h2>Almost <em>magic.</em></h2></div><button type="button" className="icon-plain" onClick={() => setOverlay(null)} aria-label="Close bag"><X size={21}/></button></div>
          {cartItems.length ? <><div className="bag-items">{cartItems.map(item => {
            const product = products.find(p => p.productId === item.productId);
            return <div className="bag-item" key={item.productId}><div className={`bag-thumb palette-${paletteFor(product?.name || 'gift')}`}>{giftArtFor(product?.name || '') ? <img src={`/cards/${giftArtFor(product?.name || '')}.svg`} alt=""/> : <Gift size={26}/>}</div><div className="bag-item-info"><strong>{product?.name || 'Gift card'}</strong><small>{money(product?.priceUsd)} each</small><div className="quantity-control"><button type="button" aria-label="Remove one" disabled={cartBusy} onClick={() => void changeQuantity(item, item.quantity - 1)}><Minus size={13}/></button><span>{item.quantity}</span><button type="button" aria-label="Add one" disabled={cartBusy} onClick={() => void changeQuantity(item, item.quantity + 1)}><Plus size={13}/></button></div></div><div className="bag-item-end"><strong>{money((product?.priceUsd ?? 0) * item.quantity)}</strong><button type="button" disabled={cartBusy} onClick={() => void changeQuantity(item, 0)} aria-label="Remove item"><Trash2 size={16}/></button></div></div>;
          })}</div><div className="drawer-bottom"><div className="cart-subtotal"><span>Subtotal <small>({cartCount} items)</small></span><strong>{money(cartSubtotal)}</strong></div><div className="cart-shipping"><span>Digital delivery</span><strong>Included ♡</strong></div>{balance && <div className="redeem-control"><label htmlFor="redeem-points">Use your Puffi points <span>{prettyNumber(balance.availablePoints)} available · up to {prettyNumber(maxPoints)}</span></label><div><input id="redeem-points" type="number" min="0" max={maxPoints} step="1" value={pointsToUse} onChange={event => setPointsToUse(Number(event.target.value))}/><span>points</span></div></div>}<div className="cart-total"><span>Estimated total</span><strong>{money(Math.max(0, cartSubtotal - pointsToUse * 0.1))}</strong></div><button type="button" disabled={cartBusy} onClick={() => void createCheckout()} className="btn btn-primary btn-full">{cartBusy ? 'Preparing your order…' : 'Let’s check out'} <ArrowRight size={18}/></button><p className="small-disclaimer">The final total and loyalty discount are calculated by the server before payment.</p></div></>
            : <div className="bag-empty"><div className="bag-empty-icon"><ShoppingBag size={38}/><span>♡</span></div><h3>Your bag feels lonely.</h3><p>Let’s fill it with a little bit of happy.</p><button type="button" className="btn btn-primary" onClick={browse}>Browse sweet gifts <ArrowRight size={16}/></button></div>}
        </aside>
      </div>}

      {overlay === 'auth' && <ModalShell onClose={() => setOverlay(null)} className="auth-modal"><div className="auth-decoration"><PuffiMark/><span>✦</span><span>♡</span></div><div className="eyebrow lavender center"><Heart size={13}/> HELLO, CUTIE</div><h2>{authMode === 'login' ? <>Welcome <em>back.</em></> : <>Join the <em>happy.</em></>}</h2><p>{authMode === 'login' ? 'Your next thoughtful gift is just a sign-in away.' : 'Make little moments magical. Create your account in a few taps.'}</p><form className="auth-form" onSubmit={event => void submitAuth(event)}><label>Email address<input value={authEmail} onChange={event => setAuthEmail(event.target.value)} type="email" autoComplete="email" required placeholder="you@example.com"/></label><label>Password<input value={authPassword} onChange={event => setAuthPassword(event.target.value)} type="password" autoComplete={authMode === 'login' ? 'current-password' : 'new-password'} minLength={authMode === 'register' ? 8 : undefined} required placeholder="••••••••"/></label><button type="submit" disabled={authBusy} className="btn btn-primary btn-full">{authBusy ? 'One moment…' : authMode === 'login' ? 'Sign in to Puffi' : 'Create my account'} <ArrowRight size={18}/></button></form><div className="auth-switch">{authMode === 'login' ? "New around here?" : 'Already part of the fun?'} <button type="button" onClick={() => setAuthMode(authMode === 'login' ? 'register' : 'login')}>{authMode === 'login' ? 'Create an account' : 'Sign in'}</button></div><div className="auth-security"><LockKeyhole size={13}/> Your account stays with you.</div></ModalShell>}

      {overlay === 'checkout' && <ModalShell onClose={() => setOverlay(null)} className="checkout-modal"><div className="checkout-icon"><CreditCard size={24}/></div><div className="eyebrow lavender center">ALMOST THERE!</div><h2>{successfulPayment ? <>It’s a <em>happy ending!</em></> : cancelledOrder ? <>See you <em>next time.</em></> : <>Ready for a <em>little magic?</em></>}</h2><p>You're making someone's day. Here's your order, all wrapped up.</p>{order ? <><div className="order-summary"><div><span>ORDER</span><strong>#{order.orderId.slice(0, 8).toUpperCase()}</strong></div><div><span>{order.items.reduce((sum, item) => sum + item.quantity, 0)} items</span><strong>{money(order.subtotalUsd)}</strong></div>{order.loyaltyPointsUsed > 0 && <div><span>Puffi points · {order.loyaltyPointsUsed}</span><strong className="discount">−{money(order.loyaltyDiscountUsd)}</strong></div>}<div className="order-amount"><span>Amount due</span><strong>{money(order.totalUsd)}</strong></div></div><div className={`payment-message ${successfulPayment ? 'success' : payment?.paymentStatus === 'Failed' || cancelledOrder ? 'danger' : 'waiting'}`}>{successfulPayment ? <CheckCircle2 size={20}/> : payment?.paymentStatus === 'Failed' || cancelledOrder ? <CircleAlert size={20}/> : <Clock3 size={20}/>}<span>{successfulPayment ? 'Paid! Your cards are ready to discover.' : cancelledOrder ? 'This order has been cancelled.' : pendingPayment ? 'Your payment is processing. Check its status.' : payment?.paymentStatus === 'Failed' ? 'Payment was declined. You can try again.' : 'Your order is created. Ready for the next step.'}</span></div><div className="checkout-actions">{successfulPayment ? <button type="button" className="btn btn-primary btn-full" onClick={() => go('collection')}>See my gift cards <ArrowRight size={18}/></button> : !cancelledOrder && pendingPayment ? <button type="button" className="btn btn-primary btn-full" disabled={paymentBusy} onClick={() => void reconcilePayment()}>{paymentBusy ? 'Checking…' : 'Check payment status'} <RefreshCw size={17}/></button> : !cancelledOrder && <><button type="button" className="btn btn-primary btn-full" disabled={paymentBusy} onClick={() => void pay()}>{paymentBusy ? 'Processing…' : payment?.paymentStatus === 'Failed' ? 'Try another payment' : 'Confirm payment'} <ArrowRight size={18}/></button><button type="button" className="btn btn-ghost btn-full" disabled={paymentBusy} onClick={() => void cancelOrder()}>Cancel this order</button></>}</div><div className="small-disclaimer"><ShieldCheck size={14}/> Course-project simulation. No real money is charged.</div></> : <Notice>There is no order to check out.</Notice>}</ModalShell>}

      {overlay === 'reveal' && revealedCard && <ModalShell onClose={() => { setOverlay(null); setRevealedCard(null); }} className="reveal-modal"><div className="reveal-top"><div className="eyebrow lavender center">SURPRISE, SURPRISE! ✦</div><h2>It's all <em>yours!</em></h2><p>A little magic, specially for you.</p></div><div className="reveal-visual"><GiftVisual name="For someone lovely" price={revealedCard.giftCard.faceValueUsd} palette="berry"/></div><div className="reveal-code-box"><span>YOUR DIGITAL GIFT CARD CODE</span><strong>{revealedCard.code}</strong></div><button type="button" className="btn btn-primary btn-full" onClick={() => void copyCode()}><Copy size={17}/> Copy gift code</button><div className="small-disclaimer">Expires {displayDate(revealedCard.giftCard.expiresAtUtc)}. Keep your code private.</div></ModalShell>}

      {editingProduct && <ModalShell onClose={() => setEditingProduct(null)} className="edit-modal"><div className="eyebrow lavender">PUFFI STUDIO</div><h2>Edit <em>gift card.</em></h2><p>Make this little gift even better.</p><form className="auth-form" onSubmit={event => void saveEdit(event)}><label>Product name<input value={editingName} onChange={event => setEditingName(event.target.value)} required/></label><label>Price (USD)<input value={editingPrice} onChange={event => setEditingPrice(event.target.value)} type="number" min="0.01" step="0.01" required/></label><button type="submit" className="btn btn-primary btn-full" disabled={adminBusy}>{adminBusy ? 'Saving…' : 'Save changes'} <Check size={17}/></button></form></ModalShell>}

      {order && overlay !== 'checkout' && !successfulPayment && !cancelledOrder && <button type="button" className="resume-order glass-panel" onClick={() => setOverlay('checkout')}><CreditCard size={17}/><span>Resume checkout</span><ArrowUpRight size={17}/></button>}
      {toast && <div className={`toast glass-panel${toast.error ? ' toast-error' : ''}`} role="status">{toast.error ? <CircleAlert size={19}/> : <CheckCircle2 size={19}/>}<span>{toast.text}</span><button type="button" onClick={() => setToast(null)} aria-label="Dismiss notification"><X size={15}/></button></div>}
    </div>
  );
}
