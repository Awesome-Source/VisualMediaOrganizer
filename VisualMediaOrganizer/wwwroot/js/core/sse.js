// Server-Sent Events: named events with JSON payloads (snapshot, progress, finished, ping).

/**
 * Opens an event stream. handlers maps event names to callbacks receiving the parsed payload.
 * EventSource reconnects by itself; onReconnect (optional) runs when a dropped connection opens again.
 */
export function openStream(url, handlers, { onReconnect } = {}) {
  const source = new EventSource(url);
  let opened = false;

  source.addEventListener('open', () => {
    if (opened && onReconnect) onReconnect();
    opened = true;
  });

  for (const [eventName, handler] of Object.entries(handlers)) {
    source.addEventListener(eventName, (event) => handler(JSON.parse(event.data)));
  }

  return { close: () => source.close() };
}
