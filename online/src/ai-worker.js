import { calculateMove } from './ai-engine.js';
self.onmessage = ({ data }) => self.postMessage(calculateMove(data));
