// Building DOM elements, shared by the shell's pages.

/** A new element with properties set and children appended; null, undefined and false children are left out. */
export function element(name, properties = {}, ...children) {
  const node = Object.assign(document.createElement(name), properties);
  node.append(...children.filter(child => child !== null && child !== undefined && child !== false));
  return node;
}
