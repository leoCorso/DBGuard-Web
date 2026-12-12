import { version } from '../../package.json';

export const environment = {
    api: {
        uri: '/api'
    },
    version: version,
    inactivityTimes: {
        idleSeconds: 840,
        warningSeconds: 60
    },
    googleAnalytics: {
        measurementId: 'G-5R5DDYWXFY'
    },
    primeng: {
        license: 'PRIMENG_LICENSE'
    }
};