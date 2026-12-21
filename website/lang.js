// Picks the language of runnersdesk.com, see ADR 0031.
// Loaded synchronously in <head>, so a redirect happens before the page is drawn.
(function () {
  'use strict';

  /** Key under which the visitor's own choice is kept; nothing else is stored. */
  var KEY = 'runnersdesk.lang';

  /** Reads the stored choice; storage can be blocked (private mode, settings), which counts as "no choice". */
  function readChoice() {
    try {
      return localStorage.getItem(KEY);
    } catch (e) {
      return null;
    }
  }

  /** Keeps the visitor's choice; failing silently only means the browser language decides next time. */
  function storeChoice(lang) {
    try {
      localStorage.setItem(KEY, lang);
    } catch (e) {
      // Ignore: see above.
    }
  }

  // A click on the switch link is an explicit choice, which wins over the browser language from then on.
  // The link itself works without this script; the script only remembers it.
  document.addEventListener('click', function (event) {
    var link = event.target.closest ? event.target.closest('a[hreflang]') : null;
    if (link) {
      storeChoice(link.getAttribute('hreflang'));
    }
  });

  var page = document.documentElement.lang;
  var choice = readChoice();

  if (!choice) {
    // Crawlers usually report English; redirecting them would hide the German page from search engines,
    // which reach both versions through the hreflang links instead.
    if (/bot|crawl|spider|slurp/i.test(navigator.userAgent)) {
      return;
    }
    // Only the first preferred language counts: German for German speakers, English for everyone else.
    var first = (navigator.languages && navigator.languages[0]) || navigator.language || '';
    // Without an explicit choice only the German start page redirects. Someone who opened en.html directly,
    // for example from a link, gets what they asked for.
    if (page === 'de' && !/^de\b/i.test(first)) {
      location.replace('en.html');
    }
    return;
  }

  if (choice === 'en' && page === 'de') {
    location.replace('en.html');
  } else if (choice === 'de' && page === 'en') {
    location.replace('./');
  }
})();
