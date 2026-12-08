export type Product = {
  id: string; name: string; type: string; franchise: string; description: string;
  price: number; stock: number; eTag: string; updatedAtUtc: string; inStock: boolean;
};
export type CartLine = { productId: string; productName: string; quantity: number; unitPrice: number };
export type Cart = { userId: string; lines: CartLine[]; warnings: CartWarning[] };
export type CartWarning = { productId: string; message: string; previousPrice?: number; newPrice?: number };
export type Order = { id: string; userId: string; lines: CartLine[]; total: number; createdAtUtc: string };
export type Page<T> = { items: T[]; continuationToken?: string };

const base = "/api/v1";
async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const headers = new Headers(init?.headers);
  headers.set("X-Correlation-ID", crypto.randomUUID());
  headers.set("Content-Type", "application/json");
  const response = await fetch(`${base}${path}`, { ...init, headers });
  if (!response.ok) {
    const problem = await response.json().catch(() => ({ title: "Request failed", detail: "Please retry." }));
    throw new Error(problem.detail || problem.title || "Request failed");
  }
  return response.json();
}

export const api = {
  products: (params = "") => request<Page<Product>>(`/products${params}`),
  cart: (user: string) => request<Cart>(`/carts/${user}`),
  addLine: (user: string, productId: string, quantity: number) =>
    request<Cart>(`/carts/${user}/lines`, { method: "PUT", body: JSON.stringify({ requestId: crypto.randomUUID(), productId, quantity }) }),
  removeLine: (user: string, productId: string) =>
    request<Cart>(`/carts/${user}/lines/${productId}`, { method: "DELETE", headers: { "X-Request-ID": crypto.randomUUID() } }),
  checkout: (user: string, acceptPriceAndStockChanges: boolean) =>
    request<Order>(`/carts/${user}/checkout`, { method: "POST", body: JSON.stringify({ orderId: crypto.randomUUID(), acceptPriceAndStockChanges }) }),
  orders: (user: string, params = "") => request<Page<Order>>(`/users/${user}/orders${params}`)
};

export const rupees = (value: number) =>
  new Intl.NumberFormat("en-IN", { style: "currency", currency: "INR", minimumFractionDigits: 2 }).format(value);
