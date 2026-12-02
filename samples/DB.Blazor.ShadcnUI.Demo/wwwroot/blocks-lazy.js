// Mounts a block preview only while it is near the viewport. Every preview is a full Blazor app
// in an iframe, so a gallery page with dozens of blocks must not keep them all alive at once.
const observers = new WeakMap();

export function observe(element, dotNetRef) {
  if (!element) {
    return;
  }

  const notify = (method) => {
    dotNetRef.invokeMethodAsync(method).catch(() => {
      // The component was disposed while the observer callback was in flight.
    });
  };

  if (!("IntersectionObserver" in window)) {
    notify("LoadPreview");
    return;
  }

  const observer = new IntersectionObserver(
    (entries) => {
      for (const entry of entries) {
        notify(entry.isIntersecting ? "LoadPreview" : "UnloadPreview");
      }
    },
    { rootMargin: "1200px 0px" },
  );

  observers.set(element, observer);
  observer.observe(element);
}

export function unobserve(element) {
  const observer = observers.get(element);
  if (observer) {
    observer.disconnect();
    observers.delete(element);
  }
}
