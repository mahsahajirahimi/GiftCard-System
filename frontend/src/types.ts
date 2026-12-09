export type Page = 'discover' | 'collection' | 'rewards' | 'studio';
export type ProductCategory = 'all' | 'gaming' | 'shopping' | 'lifestyle';
export type Overlay = 'auth' | 'bag' | 'checkout' | 'reveal' | null;

export interface User {
  userId: string;
  email: string;
  role: 'Customer' | 'Admin' | string;
}
export interface AccessToken {
  token: string;
  expiresAtUtc: string;
}
export interface CatalogProduct {
  productId: string;
  name: string;
  priceUsd: number;
  faceValueUsd: number;
  isActive: boolean;
}
export interface CartItem {
  productId: string;
  quantity: number;
}
export interface ShoppingCart {
  customerId: string;
  items: CartItem[];
}
export interface OrderItem {
  id: string;
  productId: string;
  productName: string;
  quantity: number;
  unitPriceUsd: number;
  faceValueUsd: number;
  lineTotalUsd: number;
}
export interface OrderDetails {
  orderId: string;
  customerId: string;
  status: string;
  subtotalUsd: number;
  discountUsd: number;
  totalUsd: number;
  items: OrderItem[];
  loyaltyPointsUsed: number;
  loyaltyDiscountUsd: number;
}
export interface PaymentDetails {
  paymentId: string;
  orderId: string;
  amountUsd: number;
  paymentStatus: 'Pending' | 'Succeeded' | 'Failed' | string;
  orderStatus: string;
  gatewayTransactionId: string | null;
  failureReason: string | null;
}
export interface GiftCard {
  id: string;
  orderId: string;
  orderItemId: string;
  unitNumber: number;
  faceValueUsd: number;
  status: string;
  issuedAtUtc: string;
  expiresAtUtc: string;
  deliveredAtUtc: string | null;
}
export interface RevealedGiftCard {
  giftCard: GiftCard;
  code: string;
}
export interface LoyaltyBalance {
  availablePoints: number;
  reservedPoints: number;
  lifetimeEarnedPoints: number;
  lifetimeRedeemedPoints: number;
}
export interface LoyaltyHistoryEntry {
  entryId: string;
  orderId: string;
  type: string;
  status: string;
  points: number;
  paidAmountUsd: number | null;
  createdAtUtc: string | null;
}
export interface LoyaltyHistoryPage {
  page: number;
  pageSize: number;
  totalCount: number;
  items: LoyaltyHistoryEntry[];
}
export const money = (value: number | undefined | null) =>
  new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD', maximumFractionDigits: 2 }).format(value ?? 0);
export const prettyNumber = (value: number | undefined | null) =>
  new Intl.NumberFormat('en-US').format(value ?? 0);

export function categoryOf(name: string): Exclude<ProductCategory, 'all'> {
  if (/steam|gaming|game|play more|xbox|playstation|nintendo|riot|roblox|twitch/i.test(name)) return 'gaming';
  if (/amazon|shop|fashion|store|beauty|style|market|sephora/i.test(name)) return 'shopping';
  return 'lifestyle';
}

export const previewProducts: CatalogProduct[] = [
  { productId: 'demo-1', name: 'Moonlight Gaming', priceUsd: 50, faceValueUsd: 50, isActive: true },
  { productId: 'demo-2', name: 'The Little Treat', priceUsd: 25, faceValueUsd: 25, isActive: true },
  { productId: 'demo-3', name: 'Cloud Nine Studio', priceUsd: 75, faceValueUsd: 75, isActive: true },
  { productId: 'demo-4', name: 'Cozy Coffee', priceUsd: 20, faceValueUsd: 20, isActive: true },
  { productId: 'demo-5', name: 'Play More Pass', priceUsd: 35, faceValueUsd: 35, isActive: true },
  { productId: 'demo-6', name: 'Sweet Shopping', priceUsd: 100, faceValueUsd: 100, isActive: true },
  { productId: 'demo-7', name: 'Lavender Dream', priceUsd: 25, faceValueUsd: 25, isActive: true },
  { productId: 'demo-8', name: 'Peachy Love', priceUsd: 50, faceValueUsd: 50, isActive: true },
  { productId: 'demo-9', name: 'Minty Wish', priceUsd: 75, faceValueUsd: 75, isActive: true },
  { productId: 'demo-10', name: 'Golden Glow', priceUsd: 100, faceValueUsd: 100, isActive: true },
  { productId: 'demo-11', name: 'Cherry Pop', priceUsd: 15, faceValueUsd: 15, isActive: true },
  { productId: 'demo-12', name: 'Bunny Bloom', priceUsd: 40, faceValueUsd: 40, isActive: true },
];
