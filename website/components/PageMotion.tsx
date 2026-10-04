"use client";

import { useEffect } from "react";

// Progressive enhancement: the exported HTML stays readable without JavaScript.
export default function PageMotion() {
  useEffect(() => {
    const preference = window.matchMedia("(prefers-reduced-motion: reduce)");
    const reveals = Array.from(document.querySelectorAll<HTMLElement>("[data-reveal]"));
    const ambient = Array.from(document.querySelectorAll<HTMLElement>("[data-ambient]"));
    const background = document.querySelector<HTMLElement>("[data-background]");
    const seen = new Set<HTMLElement>();
    let revealObserver: IntersectionObserver | undefined;
    let ambientObserver: IntersectionObserver | undefined;

    const reset = () => {
      revealObserver?.disconnect();
      ambientObserver?.disconnect();
      reveals.forEach(element => {
        delete element.dataset.revealState;
        element.style.removeProperty("--reveal-delay");
      });
      ambient.forEach(element => delete element.dataset.motionActive);
    };

    const configure = () => {
      reset();
      if (preference.matches || !("IntersectionObserver" in window)) return;

      try {
        revealObserver = new IntersectionObserver(entries => {
          entries.forEach(entry => {
            if (!entry.isIntersecting) return;
            const element = entry.target as HTMLElement;
            element.dataset.revealState = "visible";
            seen.add(element);
            revealObserver?.unobserve(element);
          });
        }, { threshold: 0, rootMargin: "0px 0px -32px 0px" });

        reveals.forEach(element => {
          // Never hide content already visible, reached by a hash link or keyboard focus.
          if (seen.has(element) || element.getBoundingClientRect().top < window.innerHeight) {
            seen.add(element);
            return;
          }
          const delay = Number(element.dataset.revealDelay ?? 0);
          element.style.setProperty("--reveal-delay", `${Number.isFinite(delay) ? Math.max(0, Math.min(delay, 500)) : 0}ms`);
          element.dataset.revealState = "pending";
          revealObserver?.observe(element);
        });

        ambientObserver = new IntersectionObserver(entries => {
          entries.forEach(entry => {
            (entry.target as HTMLElement).dataset.motionActive = String(entry.isIntersecting);
          });
        });
        ambient.forEach(element => ambientObserver?.observe(element));
      } catch {
        reset();
      }
    };

    const showFocusedContent = (event: FocusEvent) => {
      if (!(event.target instanceof Element)) return;
      let element: HTMLElement | null = event.target.closest("[data-reveal]");
      while (element) {
        delete element.dataset.revealState;
        element.style.removeProperty("--reveal-delay");
        seen.add(element);
        revealObserver?.unobserve(element);
        element = element.parentElement?.closest<HTMLElement>("[data-reveal]") ?? null;
      }
    };

    const syncBackgroundVisibility = () => {
      if (background) background.dataset.motionActive = String(!document.hidden);
    };

    configure();
    syncBackgroundVisibility();
    preference.addEventListener("change", configure);
    document.addEventListener("focusin", showFocusedContent);
    document.addEventListener("visibilitychange", syncBackgroundVisibility);
    return () => {
      reset();
      preference.removeEventListener("change", configure);
      document.removeEventListener("focusin", showFocusedContent);
      document.removeEventListener("visibilitychange", syncBackgroundVisibility);
      if (background) delete background.dataset.motionActive;
    };
  }, []);

  return null;
}
