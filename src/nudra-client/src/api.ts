export interface Product {
  id: string; sku: string; barcode?: string; section: string; subGroup: string;
  brand?: string; nameFull: string; nameAr?: string; size?: string; unit: string;
  labelsPerRoll?: number; imageUrl?: string; storeProductId?: string; storeCategory?: string;
  priceIncl?: number; priceExTax?: number; taxRatePct: number; discountPct: number;
  priceAfterDiscountIncl?: number; dealerPrice?: number; minPrice?: number; costPrice?: number;
  lowestPrice?: number; minimumSet: boolean;
  qtyCompany: number; qtyWarehouse: number; qtySahab: number; totalQty: number;
  totalLabelsKnown?: number; availability: string; isActive: boolean; onSale: boolean;
  saleUntil?: string; isPinned: boolean; condition?: string; review?: string;
  description?: string; descriptionAr?: string; source?: string; notes?: string;
  noteForSales?: string; supplier?: string; missingFromStore: boolean;
}

export interface CatalogResult {
  products: Product[];
  sections: { section: string; count: number }[];
  subGroups: { subGroup: string; count: number }[];
  saleCount: number; totalVisible: number; sizes: string[];
}

export interface Deployment {
  id: string; productId: string; nameEn: string; nameAr?: string; description?: string;
  oneTimePrice?: number; monthlyPrice?: number; yearlyPrice?: number; setupFee?: number;
  minPrice?: number; includedUsers?: number; includedBranches?: number; includedStorage?: string;
  isActive: boolean; isDefault: boolean; sortOrder: number;
}
export interface Module {
  id: string; productId: string; nameEn: string; nameAr?: string; description?: string;
  kind: string; pricingType: string; pricingUnit: string;
  oneTimePrice?: number; monthlyPrice?: number; yearlyPrice?: number; minPrice?: number;
  isActive: boolean; defaultSelected: boolean; sortOrder: number;
}
export interface Configurator {
  productId: string; sku: string; nameFull: string; legacyPriceIncl?: number;
  deployments: Deployment[]; modules: Module[];
}
export interface ConfigureResult {
  oneTime: number; monthly: number; yearly: number; priceToConfirm: boolean;
  summary: string; configurationJson: string;
}

const TOKEN_KEY = 'nudra_token';
const ROLE_KEY = 'nudra_role';
export const getToken = () => localStorage.getItem(TOKEN_KEY);
export const getRole = () => localStorage.getItem(ROLE_KEY);
export function setSession(token: string, role: string) {
  localStorage.setItem(TOKEN_KEY, token); localStorage.setItem(ROLE_KEY, role);
}
export function clearSession() { localStorage.removeItem(TOKEN_KEY); localStorage.removeItem(ROLE_KEY); }

export async function api<T>(path: string, options: RequestInit = {}): Promise<T> {
  const headers: Record<string, string> = { ...(options.headers as Record<string, string> || {}) };
  const token = getToken();
  if (token) headers['Authorization'] = `Bearer ${token}`;
  if (options.body && !(options.body instanceof FormData)) headers['Content-Type'] = 'application/json';
  const resp = await fetch(path, { ...options, headers });
  if (resp.status === 401) { clearSession(); location.href = '/'; throw new Error('Session expired.'); }
  if (!resp.ok) {
    let msg = `Request failed (${resp.status})`;
    try { const j = await resp.json(); if (j.error) msg = j.error; } catch { /* keep default */ }
    throw new Error(msg);
  }
  return resp.json() as Promise<T>;
}

export const money = (v?: number | null) =>
  v === null || v === undefined ? '—' : v.toFixed(2);
