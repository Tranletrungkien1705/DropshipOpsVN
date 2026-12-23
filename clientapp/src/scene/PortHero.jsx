// Shows the port scene behind the headline. The picture is there at once; the 3D takes over when it is ready,
// and the picture stays if the machine has no WebGL.
import React, { useEffect, useRef, useState } from 'react';
import poster from './port-poster.jpg';

const level = () => document.documentElement.getAttribute('data-vm') || 'on';

export default function PortHero({ steps, onPick }) {
  const canvas = useRef(null);
  const scene = useRef(null);
  const pick = useRef(onPick);
  pick.current = onPick;
  const [ready, setReady] = useState(false);
  const [on, setOn] = useState(-1);
  const labels = steps.map((s) => s.label).join('|');

  useEffect(() => {
    let gone = false;
    const start = () => import('./portScene.js').then(({ createPortScene }) => {
      if (gone) return;
      scene.current = createPortScene(canvas.current, { labels: labels.split('|'), onHover: setOn, onPick: (i) => pick.current(i), onReady: () => setReady(true), onLost: () => setReady(false) });
      scene.current.setLevel(level());
    }).catch((err) => console.info('3D scene is off, showing the picture:', err.message));
    const id = setTimeout(start, 60); // let the headline paint first
    const attr = new MutationObserver(() => scene.current?.setLevel(level()));
    attr.observe(document.documentElement, { attributes: true, attributeFilter: ['data-vm'] });
    return () => { gone = true; clearTimeout(id); attr.disconnect(); scene.current?.stop(); scene.current = null; };
  }, [labels]);

  const focus = (i) => { setOn(i); scene.current?.focus(i); };
  const now = steps[on];
  return (
    <>
      <div className={`ph-scene${ready ? ' is-ready' : ''}`} data-hover={on}>
        <img src={poster} alt="" fetchpriority="high" />
        <canvas ref={canvas} aria-hidden="true" />
        <div className="ph-shade" />
      </div>
      <div className="ph-stops" role="group" aria-label="6 bước bán hàng">
        {steps.map((s, i) => <button key={s.label} type="button" onFocus={() => focus(i)} onBlur={() => focus(-1)} onClick={() => onPick(i)}>{`Bước ${i + 1}: ${s.label}`}</button>)}
      </div>
      <p className="ph-now" aria-live="polite">{now ? <><strong>{`Bước ${on + 1}. ${now.label}`}</strong> {now.note}</> : 'Rê chuột vào container để xem từng bước'}</p>
    </>
  );
}
