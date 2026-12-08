import { useEffect, useState } from "react";
import { api, rupees, type Cart, type Order, type Product } from "./api";
import "./App.css";

const user = "asha";

const franchiseColors: Record<string, string> = {
  "Mumbai Indians": "mi",
  "Chennai Super Kings": "csk",
  "Royal Challengers Bengaluru": "rcb",
  "Kolkata Knight Riders": "kkr",
};

const productImages: Record<string, string> = {
  jersey: "/images/jersey.svg",
  cap: "/images/cap.svg",
  flag: "/images/flag.svg",
  "signed photograph": "/images/signed-photo.svg",
};

function App() {
  const [products, setProducts] = useState<Product[]>([]);
  const [cart, setCart] = useState<Cart>({ userId: user, lines: [], warnings: [] });
  const [orders, setOrders] = useState<Order[]>([]);
  const [name, setName] = useState("");
  const [type, setType] = useState("");
  const [franchise, setFranchise] = useState("");
  const [continuation, setContinuation] = useState<string | undefined>();
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(false);
  const [actionLoading, setActionLoading] = useState("");
  const [activeView, setActiveView] = useState<"shop" | "orders">("shop");

  const loadProducts = async (next?: string) => {
    setLoading(true);
    setError("");
    try {
      const query = new URLSearchParams({ pageSize: "20" });
      if (name) query.set("name", name);
      if (type) query.set("type", type);
      if (franchise) query.set("franchise", franchise);
      if (next) query.set("continuationToken", next);
      const page = await api.products(`?${query}`);
      setProducts(next ? [...products, ...page.items] : page.items);
      setContinuation(page.continuationToken);
    } catch {
      setError("The store could not be reached. Make sure the API is running.");
    } finally {
      setLoading(false);
    }
  };

  const loadCart = async () => {
    try { setCart(await api.cart(user)); } catch {
      setCart({ userId: user, lines: [], warnings: [] });
    }
  };

  const loadOrders = async () => {
    try { setOrders((await api.orders(user)).items); } catch { setOrders([]); }
  };

  useEffect(() => {
    void loadProducts();
    void loadCart();
    void loadOrders();
  }, []);

  const add = async (product: Product) => {
    setActionLoading(product.id);
    setError("");
    try {
      const currentQuantity = cart.lines.find(line => line.productId === product.id)?.quantity ?? 0;
      setCart(await api.addLine(user, product.id, currentQuantity + 1));
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setActionLoading("");
    }
  };

  const changeQuantity = async (productId: string, quantity: number) => {
    const line = cart.lines.find(item => item.productId === productId);
    if (!line) return;
    if (quantity < 1) {
      await remove(productId);
      return;
    }

    setActionLoading(productId);
    setError("");
    try {
      setCart(await api.addLine(user, productId, quantity));
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setActionLoading("");
    }
  };

  const remove = async (productId: string) => {
    setActionLoading(productId);
    try { setCart(await api.removeLine(user, productId)); }
    catch (e) { setError((e as Error).message); }
    finally { setActionLoading(""); }
  };

  const checkout = async () => {
    setActionLoading("checkout");
    setError("");
    try {
      await api.checkout(user, cart.warnings.length > 0);
      await loadCart();
      await loadOrders();
      setActiveView("orders");
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setActionLoading("");
    }
  };

  const total = cart.lines.reduce((sum, line) => sum + line.unitPrice * line.quantity, 0);

  return (
    <div className="app-shell">
      <header className="topbar">
        <button className="brand" onClick={() => setActiveView("shop")} aria-label="IPL Store home">
          <span className="brand-mark">IPL</span>
          <span>FRANCHISE STORE</span>
        </button>
        <nav aria-label="Main navigation">
          <button className={activeView === "shop" ? "nav-active" : ""} onClick={() => setActiveView("shop")}>Shop</button>
          <button className={activeView === "orders" ? "nav-active" : ""} onClick={() => setActiveView("orders")}>My orders</button>
        </nav>
        <div className="account">
          <span className="welcome">Welcome, <strong>Asha</strong></span>
          <span className="avatar" aria-hidden="true">A</span>
        </div>
      </header>

      {error && (
        <div className="connection-banner" role="alert">
          <span>{error}</span>
          <button onClick={() => void loadProducts()}>Try again</button>
        </div>
      )}

      {activeView === "shop" ? (
        <main className="shop-layout">
          <section className="shop-content" aria-labelledby="catalogue-heading">
            <div className="hero">
              <div>
                <span className="eyebrow">Official franchise merchandise</span>
                <h1>Wear your team.<br /><em>Own the moment.</em></h1>
              </div>
              <div className="hero-ball" aria-hidden="true"><span>IPL</span></div>
            </div>

            <form className="filter-bar" onSubmit={(e) => { e.preventDefault(); void loadProducts(); }}>
              <label>
                <span>Search</span>
                <input value={name} onChange={e => setName(e.target.value)} placeholder="Jersey, cap, photo..." />
              </label>
              <label>
                <span>Category</span>
                <select value={type} onChange={e => setType(e.target.value)}>
                  <option value="">All categories</option>
                  <option value="jersey">Jerseys</option>
                  <option value="cap">Caps</option>
                  <option value="flag">Flags</option>
                  <option value="signed photograph">Signed photographs</option>
                </select>
              </label>
              <label>
                <span>Franchise</span>
                <select value={franchise} onChange={e => setFranchise(e.target.value)}>
                  <option value="">All franchises</option>
                  <option>Mumbai Indians</option>
                  <option>Chennai Super Kings</option>
                  <option>Royal Challengers Bengaluru</option>
                  <option>Kolkata Knight Riders</option>
                </select>
              </label>
              <button className="search-button" type="submit" disabled={loading}>
                {loading ? "Searching…" : "Search"}
              </button>
            </form>

            <div className="section-heading">
              <div>
                <span className="eyebrow">Curated for fans</span>
                <h2 id="catalogue-heading">Shop merchandise</h2>
              </div>
              <span className="result-count">{products.length} {products.length === 1 ? "product" : "products"}</span>
            </div>

            {loading ? (
              <div className="product-grid" aria-live="polite">
                {[1, 2, 3, 4].map(i => <div className="product-card skeleton" key={i}><div /><span /><span /></div>)}
              </div>
            ) : products.length ? (
              <div className="product-grid">
                {products.map(p => {
                  const quantityInBag = cart.lines.find(line => line.productId === p.id)?.quantity ?? 0;
                  const maxQuantity = Math.min(10, p.stock);
                  const limitReached = quantityInBag >= maxQuantity;
                  return (
                  <article className="product-card" key={p.id}>
                    <div className={`product-art ${franchiseColors[p.franchise] || "other"}`}>
                      <span className="product-tag">{p.type}</span>
                      <img
                        className="product-image"
                        src={productImages[p.type] || "/images/jersey.svg"}
                        alt={`${p.name} merchandise`}
                      />
                      <span className="team-letter">{p.franchise.split(" ").map(word => word[0]).join("").slice(0, 3)}</span>
                    </div>
                    <div className="product-info">
                      <span className="franchise-name">{p.franchise}</span>
                      <h3>{p.name}</h3>
                      <div className="price-row">
                        <strong>{rupees(p.price)}</strong>
                        <span className={p.inStock ? "stock in" : "stock out"}>{p.inStock ? `${p.stock} in stock` : "Out of stock"}</span>
                      </div>
                      {quantityInBag > 0 && (
                        <p className="in-bag-note">
                          In your bag · {quantityInBag}
                          {limitReached && p.stock > 0 && (
                            <span className="stock-limit-note">Only {p.stock} {p.stock === 1 ? "item" : "items"} available</span>
                          )}
                        </p>
                      )}
                      <button
                        className="add-button"
                        disabled={!p.inStock || limitReached || actionLoading === p.id}
                        onClick={() => void add(p)}
                      >
                        {actionLoading === p.id ? "Updating…" : !p.inStock ? "Out of stock" : limitReached ? `Only ${p.stock} available` : "Add to bag"}
                      </button>
                    </div>
                  </article>
                  );
                })}
              </div>
            ) : (
              <div className="empty-state">
                <span aria-hidden="true">◈</span>
                <h3>No merchandise found</h3>
                <p>Try another search or clear the filters.</p>
                <button onClick={() => { setName(""); setType(""); setFranchise(""); void loadProducts(); }}>Clear filters</button>
              </div>
            )}

            {continuation && (
              <button className="load-more" onClick={() => void loadProducts(continuation)}>Load more</button>
            )}
          </section>

          <aside className="bag-panel" aria-labelledby="cart-heading">
            <div className="bag-heading">
              <div>
                <span className="eyebrow">Your selection</span>
                <h2 id="cart-heading">Shopping bag</h2>
              </div>
              <span className="bag-count">{cart.lines.reduce((sum, line) => sum + line.quantity, 0)}</span>
            </div>

            {cart.warnings.map(w => (
              <div key={w.productId} className="warning" role="status">
                <strong>Review update</strong>
                <span>{w.message}</span>
              </div>
            ))}

            {cart.lines.length ? (
              <div className="bag-lines">
                {cart.lines.map(line => (
                  <div className="bag-line" key={line.productId}>
                    <div className="bag-thumb">◆</div>
                    <div className="bag-line-info">
                      <h3>{line.productName}</h3>
                      <div className="quantity-control" aria-label={`Quantity for ${line.productName}`}>
                        <button
                          aria-label={`Decrease ${line.productName} quantity`}
                          disabled={actionLoading === line.productId}
                          onClick={() => void changeQuantity(line.productId, line.quantity - 1)}
                        >−</button>
                        <span aria-live="polite">{line.quantity}</span>
                        <button
                          aria-label={`Increase ${line.productName} quantity`}
                          disabled={actionLoading === line.productId || line.quantity >= Math.min(10, products.find(p => p.id === line.productId)?.stock ?? 10)}
                          onClick={() => void changeQuantity(line.productId, line.quantity + 1)}
                        >+</button>
                      </div>
                      {line.quantity >= Math.min(10, products.find(p => p.id === line.productId)?.stock ?? 10) && (
                        <span className="stock-limit-note">
                          Only {products.find(p => p.id === line.productId)?.stock ?? 10}{" "}
                          {(products.find(p => p.id === line.productId)?.stock ?? 10) === 1 ? "item" : "items"} available
                        </span>
                      )}
                      <strong>{rupees(line.unitPrice * line.quantity)}</strong>
                    </div>
                    <button
                      className="remove-button"
                      aria-label={`Remove ${line.productName}`}
                      disabled={actionLoading === line.productId}
                      onClick={() => void remove(line.productId)}
                    >×</button>
                  </div>
                ))}
              </div>
            ) : (
              <div className="empty-bag">
                <span aria-hidden="true">◇</span>
                <p>Your bag is empty</p>
                <small>Add merchandise to get started</small>
              </div>
            )}

            <div className="bag-summary">
              <div><span>Subtotal</span><strong>{rupees(total)}</strong></div>
              <div><span>Shipping</span><strong>Calculated at checkout</strong></div>
              <button
                className="checkout-button"
                disabled={cart.lines.length === 0 || actionLoading === "checkout"}
                onClick={() => void checkout()}
              >
                {actionLoading === "checkout" ? "Processing…" : cart.warnings.length ? "Accept changes & checkout" : "Proceed to checkout"}
              </button>
            </div>
          </aside>
        </main>
      ) : (
        <main className="orders-page">
          <div className="orders-heading">
            <span className="eyebrow">Account</span>
            <h1>Order history</h1>
          </div>
          {orders.length ? orders.map(order => (
            <article className="order-card" key={order.id}>
              <div className="order-meta">
                <span>Order <strong>#{order.id}</strong></span>
                <span>{new Date(order.createdAtUtc).toLocaleString("en-IN", { timeZone: "Asia/Kolkata" })}</span>
              </div>
              <div className="order-lines">
                {order.lines.map(line => (
                  <div key={line.productId}>
                    <span>{line.quantity} × {line.productName}</span>
                    <strong>{rupees(line.unitPrice * line.quantity)}</strong>
                  </div>
                ))}
              </div>
              <strong className="order-total">{rupees(order.total)}</strong>
            </article>
          )) : (
            <div className="empty-orders">
              <span aria-hidden="true">▣</span>
              <h2>No orders yet</h2>
              <p>Your confirmed orders will appear here.</p>
              <button onClick={() => setActiveView("shop")}>Start shopping</button>
            </div>
          )}
        </main>
      )}
    </div>
  );
}

export default App;
