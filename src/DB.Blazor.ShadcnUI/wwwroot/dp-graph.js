// The narrow-frame behaviour of mdxcn's GraphActivity: open on the latest weeks.
export function scrollToEnd(element) {
  if (element) {
    element.scrollLeft = element.scrollWidth;
  }
}
