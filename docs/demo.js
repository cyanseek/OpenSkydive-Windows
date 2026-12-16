(() => {
  const voice = document.getElementById("voice");
  const play = document.getElementById("speak");
  if (!voice || !play) return;
  play.hidden = false;
  play.addEventListener("click", () => {
    voice.currentTime = 0;
    voice.muted = false;
    voice.play().catch(() => voice.focus());
  });
  if (!matchMedia("(prefers-reduced-motion: reduce)").matches && !navigator.connection?.saveData) {
    voice.play().catch(() => {});
  }
})();
