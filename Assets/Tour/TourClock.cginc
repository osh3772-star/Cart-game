#ifndef KART_TOUR_CLOCK
#define KART_TOUR_CLOCK
// Match scene animation to the drive clock during deterministic editor captures.
float _TourFrame;
inline float TourSeconds() { return _TourFrame > 0 ? _TourFrame : _Time.y; }
#endif
