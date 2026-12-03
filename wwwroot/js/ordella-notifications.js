// SignalR client for Ordella real-time notifications.
// Sellers receive notifications for their own shop only; guests subscribe to a single order with its secret token.
window.ordellaNotifications = (function () {
  let connection;

  function escapeHtml(value) {
    return String(value ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  }

  function toast(title, body, link) {
    const area = document.getElementById('toast-area');
    if (!area || !window.bootstrap) return;
    const el = document.createElement('div');
    el.className = 'toast align-items-center border-0 shadow';
    el.setAttribute('role', 'status');
    el.setAttribute('aria-live', 'polite');
    el.innerHTML = `<div class="toast-header"><strong class="me-auto">${escapeHtml(title)}</strong>
      <button type="button" class="btn-close" data-bs-dismiss="toast" aria-label="Close"></button></div>
      <div class="toast-body">${escapeHtml(body)}${link ? ` <a href="${link}">View</a>` : ''}</div>`;
    area.appendChild(el);
    const t = new bootstrap.Toast(el, { delay: 8000 });
    el.addEventListener('hidden.bs.toast', () => el.parentNode && el.parentNode.removeChild(el));
    t.show();
  }

  function connect() {
    if (connection) return connection;
    connection = new signalR.HubConnectionBuilder()
      .withUrl('/hubs/notifications')
      .withAutomaticReconnect()
      .configureLogging(signalR.LogLevel.Warning)
      .build();
    return connection;
  }

  async function start() {
    try { await connection.start(); return true; }
    catch (err) { console.warn('Live updates unavailable, retrying in 5s'); setTimeout(start, 5000); return false; }
  }

  return {
    // Seller: toast + bell badge whenever a customer places an order in *this seller's* shop.
    startSeller() {
      const c = connect();
      c.on('orderPlaced', order => {
        document.querySelectorAll('[data-new-order-count]').forEach(b => {
          b.textContent = (parseInt(b.textContent || '0', 10) + 1).toString();
          b.classList.remove('d-none');
        });
        const total = Number(order.total).toLocaleString();
        toast('New order #' + order.orderNumber, `${order.customerName} ordered ${order.itemCount} item(s) — Rs. ${total}`, '/Dashboard/OrderDetails/' + order.id);
        document.dispatchEvent(new CustomEvent('ordella:orderPlaced', { detail: order }));
      });
      c.on('sellerOrderUpdated', o => { document.dispatchEvent(new CustomEvent('ordella:orderUpdated', { detail: o })); });
      return start();
    },

    // Guest: live status for one order. The secret token proves access; the server verifies it before subscribing.
    async trackOrder(token, onStatus) {
      const c = connect();
      c.on('orderStatusChanged', msg => {
        onStatus(msg);
        toast('Order update', `Order #${msg.orderNumber} is now ${msg.status}.`);
      });
      const subscribe = async () => { try { await c.invoke('TrackOrder', token); } catch { /* not accessible */ } };
      c.onreconnected(subscribe);
      if (await start()) await subscribe();
    }
  };
})();
