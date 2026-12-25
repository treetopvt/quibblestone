// ----------------------------------------------------------------------------
//  StoryText - a story filled in with its example words, which stand out. Shared by the
//  admin console's story queue and its "Try story ideas" tool.
// ----------------------------------------------------------------------------

import { Box, Typography } from '@mui/material';
import type { StoryPreviewPart } from './storyFactoryClient';

export function StoryText({ preview }: { preview: StoryPreviewPart[] }) {
  return (
    <Typography sx={{ fontWeight: 600, fontSize: 15.5, lineHeight: 1.7, color: 'text.primary' }}>
      {preview.map((part, index) => (
        <Box key={index} component="span" sx={part.isWord ? { color: 'coral.main', fontWeight: 800 } : undefined}>
          {part.text}
        </Box>
      ))}
    </Typography>
  );
}
