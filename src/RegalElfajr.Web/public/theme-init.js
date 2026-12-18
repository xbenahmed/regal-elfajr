      // Apply the saved theme before first paint, so light users never see a dark frame.
      // Same key and rules as src/app/core/theme.service.ts; keep the two in sync.
      (function () {
        var setting = null;
        try { setting = localStorage.getItem('rf.theme'); } catch (e) {}
        var light = setting === 'light' ||
          (setting !== 'dark' && !!window.matchMedia && window.matchMedia('(prefers-color-scheme: light)').matches);
        if (light) {
          document.documentElement.classList.add('light');
          document.querySelector('meta[name="theme-color"]').setAttribute('content', '#F8F3EA');
        }
      })();
