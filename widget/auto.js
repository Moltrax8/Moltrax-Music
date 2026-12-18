// Appended to /embed.js only. The self-hosted module does not modify the page.
if (!document.querySelector('moltrax-music')) {
  const panel=document.createElement('moltrax-music');
  panel.setAttribute('src', new URL('/music',import.meta.url).href);
  document.body.append(panel);
}
