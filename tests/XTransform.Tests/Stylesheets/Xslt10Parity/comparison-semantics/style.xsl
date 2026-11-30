<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:template match="/"><xsl:value-of select="library/book/@year = 2005"/>|<xsl:value-of select="library/book/@year != 2005"/>|<xsl:value-of select="library/missing = library/missing"/>|<xsl:value-of select="library/missing != 1"/>|<xsl:value-of select="library/book/author = library/book/title"/>|<xsl:value-of select="library/book/@year &lt; library/book/price"/>|<xsl:value-of select="'abc' &lt; 'abd'"/>|<xsl:value-of select="'10' &lt; '9'"/>|<xsl:value-of select="true() = 'x'"/>|<xsl:value-of select="library/book = true()"/>|<xsl:value-of select="library/missing = false()"/>|<xsl:value-of select="'1' = 1.0"/>|<xsl:value-of select="2 &lt; 1 + 1"/>|<xsl:value-of select="(0 div 0) = (0 div 0)"/>|<xsl:value-of select="(0 div 0) != (0 div 0)"/></xsl:template>
</xsl:stylesheet>
